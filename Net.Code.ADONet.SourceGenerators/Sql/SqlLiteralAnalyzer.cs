using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Net.Code.ADONet.SourceGenerators.Sql;

/// <summary>
/// ADONET003-005: checks constant SQL passed to <c>IDb.Sql</c> against the parameters and the result type of the same
/// fluent call chain. Reports only when the whole chain is known; silent otherwise.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SqlLiteralAnalyzer : DiagnosticAnalyzer
{
    const string Category = "Net.Code.ADONet.Sql";

    /// <summary>The diagnostic property that holds the parameter or column name.</summary>
    public const string NameProperty = "Name";

    internal static readonly DiagnosticDescriptor ParameterNotSupplied = new(
        id: "ADONET003",
        title: "SQL parameter is not supplied",
        messageFormat: "The SQL uses parameter '{0}', but the call chain does not supply it",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor ParameterNotUsed = new(
        id: "ADONET004",
        title: "Supplied parameter is not used in the SQL",
        messageFormat: "Parameter '{0}' is supplied, but the SQL does not use it",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor ColumnNotSelected = new(
        id: "ADONET005",
        title: "Mapped column is not in the SELECT list",
        messageFormat: "'{1}' maps column '{0}', but the SELECT list does not return it",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        [ParameterNotSupplied, ParameterNotUsed, ColumnNotSelected];

    static readonly ImmutableHashSet<string> ExecutionMethods = ImmutableHashSet.Create(
        "AsEnumerable", "Single", "AsMultiResultSet", "AsScalar", "AsNonQuery", "AsReader",
        "AsEnumerableAsync", "SingleAsync", "AsMultiResultSetAsync", "AsScalarAsync", "AsNonQueryAsync", "AsReaderAsync");

    static readonly ImmutableHashSet<string> TypedReads = ImmutableHashSet.Create(
        "AsEnumerable", "Single", "AsEnumerableAsync", "SingleAsync");

    /// <summary>Words before a <c>#name</c> that make it a T-SQL temporary table rather than a MySQL comment.</summary>
    static readonly ImmutableHashSet<string> TableKeywords = ImmutableHashSet.Create(StringComparer.OrdinalIgnoreCase,
        "FROM", "INTO", "JOIN", "TABLE", "UPDATE", "INSERT", "DELETE", "EXISTS", "APPLY");

    static readonly ImmutableHashSet<string> RoutineKeywords = ImmutableHashSet.Create(StringComparer.OrdinalIgnoreCase,
        "PROCEDURE", "PROC", "FUNCTION", "TRIGGER", "PACKAGE");

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var db = start.Compilation.GetTypeByMetadataName("Net.Code.ADONet.IDb");
            var builder = start.Compilation.GetTypeByMetadataName("Net.Code.ADONet.CommandBuilder");
            var sql = db?.GetMembers("Sql").OfType<IMethodSymbol>().FirstOrDefault();
            if (db is null || builder is null || sql is null) return;
            var symbols = new Symbols(db, sql, builder, start.Compilation.GetTypeByMetadataName("Net.Code.ADONet.MapFromDataRecordAttribute"));
            start.RegisterOperationAction(c => Analyze(c, symbols), OperationKind.Invocation);
        });
    }

    sealed class Symbols(INamedTypeSymbol db, IMethodSymbol sql, INamedTypeSymbol builder, INamedTypeSymbol? mapFromDataRecord)
    {
        public INamedTypeSymbol Builder { get; } = builder;
        public INamedTypeSymbol? MapFromDataRecord { get; } = mapFromDataRecord;

        public bool IsSql(IMethodSymbol method)
        {
            if (method.Name != "Sql" || method.Parameters.Length != 1 || !SymbolEqualityComparer.Default.Equals(method.ReturnType, Builder))
                return false;
            if (SymbolEqualityComparer.Default.Equals(method, sql)) return true;
            // a call on Db (or another IDb implementation) binds to the class method
            return method.ContainingType is { } type && type.AllInterfaces.Contains(db, SymbolEqualityComparer.Default)
                && SymbolEqualityComparer.Default.Equals(type.FindImplementationForInterfaceMember(sql), method);
        }
    }

    readonly record struct Supplied(string Name, string Written, Location Location);

    static void Analyze(OperationAnalysisContext context, Symbols symbols)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (!symbols.IsSql(invocation.TargetMethod) || invocation.Arguments.Length != 1) return;
        var sqlArgument = invocation.Arguments[0].Value;
        if (sqlArgument.ConstantValue is not { HasValue: true, Value: string text }) return;

        if (!TryCollectChain(invocation, symbols, out var supplied, out var execute)) return;

        var sql = SqlText.Parse(text);
        if (!sql.IsWellFormed) return;
        // MySQL backslash escapes ('it\'s', "a\"b") are not lexed: the string boundaries may be wrong.
        if (text.Contains("\\'") || text.Contains("\\\"")) return;
        // A '#' that is not a T-SQL temp table name may start a MySQL comment.
        if (sql.Tokens.Any(t => t.Kind == SqlTokenKind.Identifier && t.Text.All(c => c == '#'))) return;
        if (DefinesRoutine(sql.Tokens)) return;

        var sqlLocation = sqlArgument.Syntax.GetLocation();
        var suppliedNames = new HashSet<string>(supplied.Select(s => s.Name), StringComparer.OrdinalIgnoreCase);

        // ADONET003
        var possibleComments = PossibleHashComments(sql, text);
        var reported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in sql.Parameters)
        {
            if (suppliedNames.Contains(p.Name) || possibleComments.Any(r => r.Contains(p.Start))) continue;
            if (reported.Add(p.Name))
                context.ReportDiagnostic(Create(ParameterNotSupplied, sqlLocation, p.Name));
        }

        // ADONET004
        if (!sql.HasPositionalParameters && !supplied.Any(s => s.Written.StartsWith("$", StringComparison.Ordinal)) && !HasDollarName(sql.Tokens))
        {
            var used = new HashSet<string>(sql.ParameterNames, StringComparer.OrdinalIgnoreCase);
            used.UnionWith(sql.DeclaredVariables);
            foreach (var s in supplied.Where(s => !used.Contains(s.Name)))
                context.ReportDiagnostic(Create(ParameterNotUsed, s.Location, s.Name));
        }

        // ADONET005
        if (MappedType(execute, symbols) is { } type)
        {
            var select = sql.GetSelectList();
            if (!select.IsKnown || select.Columns.Any(c => c.StartsWith("#", StringComparison.Ordinal))) return;
            if (MappedColumns.Of(type) is not { } columns) return;
            var selected = new HashSet<string>(select.Columns, StringComparer.OrdinalIgnoreCase);
            foreach (var column in columns.Where(c => !selected.Contains(c)).Distinct(StringComparer.OrdinalIgnoreCase))
                context.ReportDiagnostic(Create(ColumnNotSelected, sqlLocation, column, type.Name));
        }
    }

    static Diagnostic Create(DiagnosticDescriptor descriptor, Location location, string name, params object[] more)
        => Diagnostic.Create(descriptor, location, ImmutableDictionary<string, string?>.Empty.Add(NameProperty, name), [name, .. more]);

    /// <summary>
    /// Follows the chain from <c>Sql(…)</c> up to the execution method. False when the chain is not a single
    /// expression of known calls ending in an execution method, or when a parameter call has an unknown name.
    /// </summary>
    static bool TryCollectChain(IInvocationOperation sql, Symbols symbols, out List<Supplied> supplied, out IInvocationOperation execute)
    {
        supplied = [];
        execute = null!;
        IOperation current = sql;
        while (true)
        {
            if (Next(current) is not { } call) return false;
            var method = call.TargetMethod;
            var onBuilder = SymbolEqualityComparer.Default.Equals(method.ContainingType, symbols.Builder);
            if (onBuilder && ExecutionMethods.Contains(method.Name))
            {
                execute = call;
                return true;
            }
            switch (method.Name)
            {
                case "WithTimeout" or "InTransaction" when onBuilder:
                    break;
                case "WithParameter":
                    // any overload with a name: (name, value), (name, value, dbType, size), (name, values, udtTypeName)
                    var name = call.Arguments.FirstOrDefault(a => a.Parameter is { Name: "name", Type.SpecialType: SpecialType.System_String });
                    if (name?.Value.ConstantValue is not { HasValue: true, Value: string written }) return false;
                    supplied.Add(new(Normalize(written), written, CallLocation(call)));
                    break;
                case "WithParameters" when onBuilder && method.TypeArguments.Length == 1:
                    if (PropertyNames(method.TypeArguments[0]) is not { } names) return false;
                    var location = CallLocation(call);
                    supplied.AddRange(names.Select(n => new Supplied(n, n, location)));
                    break;
                default:
                    return false;
            }
            current = call;
        }
    }

    /// <summary>The invocation that has <paramref name="receiver"/> as its receiver: the instance, or the first
    /// argument of an extension method.</summary>
    static IInvocationOperation? Next(IOperation receiver)
    {
        var parent = receiver.Parent;
        while (parent is IConversionOperation { IsImplicit: true }) { receiver = parent; parent = parent.Parent; }
        if (parent is IInvocationOperation call && call.Instance == receiver) return call;
        if (parent is IArgumentOperation { Parent: IInvocationOperation extension } argument
            && extension.Arguments.Length > 0 && extension.Arguments[0] == argument
            && extension.TargetMethod.IsStatic && extension.Syntax is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access }
            && access.Expression == receiver.Syntax)
            return extension;
        return null;
    }

    static string Normalize(string name) => name.Length > 0 && name[0] is '@' or ':' or '?' ? name.Substring(1) : name;

    /// <summary>From the method name to the closing parenthesis, so that the location is one line in a chain that
    /// spans several.</summary>
    static Location CallLocation(IInvocationOperation call)
    {
        var syntax = call.Syntax;
        if (syntax is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access })
            return Location.Create(syntax.SyntaxTree, TextSpan.FromBounds(access.Name.SpanStart, syntax.Span.End));
        return syntax.GetLocation();
    }

    /// <summary>
    /// The parameter names <c>WithParameters</c> binds for the static type: its public readable instance properties,
    /// inherited ones included. Null unless the runtime type is the static type: an anonymous type, a struct or a
    /// sealed class.
    /// </summary>
    static IReadOnlyCollection<string>? PropertyNames(ITypeSymbol type)
    {
        var known = type switch
        {
            { IsAnonymousType: true } => true,
            INamedTypeSymbol { TypeKind: TypeKind.Struct, OriginalDefinition.SpecialType: not SpecialType.System_Nullable_T } => true,
            INamedTypeSymbol { TypeKind: TypeKind.Class, IsSealed: true } => true,
            _ => false,
        };
        if (!known) return null;
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var t = type; t is not null; t = t.BaseType)
        {
            foreach (var p in t.GetMembers().OfType<IPropertySymbol>())
            {
                if (!p.IsStatic && !p.IsIndexer && p.GetMethod is { DeclaredAccessibility: Accessibility.Public })
                    names.Add(p.Name);
            }
        }
        return names;
    }

    /// <summary>The <c>[MapFromDataRecord]</c> type the chain reads into, or null.</summary>
    static ITypeSymbol? MappedType(IInvocationOperation execute, Symbols symbols)
    {
        var method = execute.TargetMethod;
        if (symbols.MapFromDataRecord is null || !TypedReads.Contains(method.Name) || method.TypeArguments.Length != 1) return null;
        var type = method.TypeArguments[0];

        var selector = execute.Arguments.FirstOrDefault(a => a.Parameter?.Name == "selector");
        if (selector is not null)
        {
            // only the generated To<Type> method, passed as a method group
            if (selector.Value is not IDelegateCreationOperation { Target: IMethodReferenceOperation { Method: var target } }
                || !target.IsStatic || target.Name != "To" + type.Name || target.ContainingType?.Name != type.Name + "Mapper"
                || !SymbolEqualityComparer.Default.Equals(target.ReturnType, type))
                return null;
        }

        var mapped = type.GetAttributes().Any(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, symbols.MapFromDataRecord));
        return mapped && (type.TypeKind == TypeKind.Class || type.IsRecord) ? type : null;
    }

    /// <summary><c>CREATE</c>/<c>ALTER</c> … <c>PROCEDURE</c>/<c>FUNCTION</c>/<c>TRIGGER</c>/<c>PACKAGE</c>: the body
    /// has its own parameters and variables.</summary>
    static bool DefinesRoutine(ImmutableArray<SqlToken> tokens)
    {
        for (var i = 0; i < tokens.Length; i++)
        {
            if (!tokens[i].IsKeyword("CREATE") && !tokens[i].IsKeyword("ALTER")) continue;
            for (var j = i + 1; j < tokens.Length && j <= i + 8; j++)
            {
                if (tokens[j].Kind == SqlTokenKind.Identifier && RoutineKeywords.Contains(tokens[j].Text)) return true;
            }
        }
        return false;
    }

    /// <summary>A SQLite <c>$name</c> parameter: a <c>$</c> directly followed by a word.</summary>
    static bool HasDollarName(ImmutableArray<SqlToken> tokens)
    {
        for (var i = 0; i + 1 < tokens.Length; i++)
        {
            if (tokens[i].IsOperator("$") && tokens[i + 1].Kind == SqlTokenKind.Identifier && tokens[i + 1].Start == tokens[i].Start + 1)
                return true;
        }
        return false;
    }

    /// <summary>
    /// For each <c>#name</c> that is not clearly a T-SQL temporary table (after <c>FROM</c>, <c>INTO</c>, <c>JOIN</c>,
    /// … or before <c>.</c>), the rest of its line: it may be a MySQL comment.
    /// </summary>
    static List<TextSpan> PossibleHashComments(SqlText sql, string text)
    {
        var result = new List<TextSpan>();
        var tokens = sql.Tokens;
        for (var i = 0; i < tokens.Length; i++)
        {
            var t = tokens[i];
            if (t.Kind != SqlTokenKind.Identifier || t.Text[0] != '#') continue;
            var table = (i > 0 && tokens[i - 1].Kind == SqlTokenKind.Identifier && TableKeywords.Contains(tokens[i - 1].Text))
                || (i + 1 < tokens.Length && tokens[i + 1].IsOperator("."));
            if (table) continue;
            var end = text.IndexOf('\n', t.Start);
            result.Add(TextSpan.FromBounds(t.Start, end < 0 ? text.Length : end));
        }
        return result;
    }
}

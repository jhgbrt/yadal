using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Net.Code.ADONet.SourceGenerators
{
    [Generator]
    public class MappingGenerator : IIncrementalGenerator
    {
        const string AttributeName = "Net.Code.ADONet.MapFromDataRecordAttribute";
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            var types = context.SyntaxProvider
                .ForAttributeWithMetadataName(
                    AttributeName,
                    predicate: (node, _) => node is ClassDeclarationSyntax or RecordDeclarationSyntax,
                    transform: GetMapperInfo
                )
                .Where(t => t is not null)
                .Collect()
                .SelectMany((x,_) => x.Distinct());

            // IMapFromDataRecord<T> has a static abstract member: implement it only where the runtime, the
            // language version and the referenced library support it. Elsewhere only <Type>Mapper is generated.
            var implementsInterface = context.CompilationProvider.Select((compilation, _) =>
                compilation.SupportsRuntimeCapability(RuntimeCapability.VirtualStaticsInInterfaces)
                && compilation is CSharpCompilation { LanguageVersion: >= LanguageVersion.CSharp11 }
                && compilation.GetTypeByMetadataName(InterfaceName) is not null);

            context.RegisterSourceOutput(types.Combine(implementsInterface), (spc, pair) => GenerateCode(spc, pair.Left, pair.Right));
        }

        const string InterfaceName = "Net.Code.ADONet.IMapFromDataRecord`1";


        private static MapperInfo GetMapperInfo(
            GeneratorAttributeSyntaxContext context,
            CancellationToken cancellationToken)
        {
            var type = (INamedTypeSymbol)context.TargetSymbol;
            var mapper = new MapperInfo(type);
            return mapper;
        }
      
        internal static readonly DiagnosticDescriptor UnsupportedPropertyType = new(
            id: "ADONET001",
            title: "Unsupported property type",
            messageFormat: "Property '{0}' of type '{1}' cannot be mapped from a data record; no mapper is generated for '{2}'",
            category: "Net.Code.ADONet",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        internal static readonly DiagnosticDescriptor NotPartial = new(
            id: "ADONET002",
            title: "Type is not partial",
            messageFormat: "'{0}' is not partial, so '{1}' does not implement IMapFromDataRecord<{1}> and cannot be read with AsEnumerable<T>(); declare '{1}' and every type that contains it partial. {1}Mapper is still generated.",
            category: "Net.Code.ADONet",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        private static void GenerateCode(SourceProductionContext context, MapperInfo mapper, bool implementsInterface)
        {
            var unsupported = mapper.Properties.Where(p => p.Getter is null).ToList();
            foreach (var p in unsupported)
            {
                context.ReportDiagnostic(Diagnostic.Create(UnsupportedPropertyType, p.Location, p.Name, p.TypeName, mapper.Name));
            }
            if (unsupported.Count > 0) return;

            if (implementsInterface && mapper.NotPartial is { } notPartial)
            {
                context.ReportDiagnostic(Diagnostic.Create(NotPartial, notPartial.Location, notPartial.Name, mapper.Name));
            }

            var result = SourceGenerationHelper.GenerateExtensionClass(mapper, implementsInterface && mapper.NotPartial is null);
            context.AddSource(result.HintName, result.Text);
        }
    }

  

}
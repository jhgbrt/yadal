using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;


namespace Net.Code.ADONet.Tests.Unit;

/// <summary>
/// The shape of the public API: no dynamic, one async method per operation, sync and async read methods in pairs.
/// </summary>
public class PublicApiTests
{
    static readonly Assembly Library = typeof(CommandBuilder).Assembly;

    // C# 14 extension blocks also compile to nested types with unspeakable names; their members are the same
    // methods as the static methods on the containing class, which are checked.
    static IEnumerable<Type> PublicTypes => Library.GetExportedTypes().Where(t => !t.Name.Contains('<') && !t.Name.Contains('$'));

    static IEnumerable<MethodInfo> PublicMethods(Type type) => type
        .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
        .Where(m => !m.IsSpecialName || m.Name.StartsWith("get_") || m.Name.StartsWith("set_"));

    static bool IsDynamic(ICustomAttributeProvider p) => p.IsDefined(typeof(DynamicAttribute), false);

    [Test]
    public async Task NoPublicMember_HasDynamicInItsSignature()
    {
        var offenders =
            from type in PublicTypes
            from member in type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            where member switch
            {
                MethodInfo m => IsDynamic(m.ReturnParameter) || m.GetParameters().Any(IsDynamic),
                ConstructorInfo c => c.GetParameters().Any(IsDynamic),
                PropertyInfo p => IsDynamic(p),
                FieldInfo f => IsDynamic(f),
                _ => false
            }
            select $"{type.FullName}.{member.Name}";

        await Assert.That(offenders).IsEmpty();
    }

    [Test]
    public async Task CommandBuilder_HasNoSelect()
    {
        await Assert.That(typeof(CommandBuilder).GetMember("Select", BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)).IsEmpty();
    }

    static bool IsAsync(MethodInfo m)
    {
        var r = m.ReturnType;
        if (r.IsGenericType) r = r.GetGenericTypeDefinition();
        return r == typeof(System.Threading.Tasks.Task) || r == typeof(System.Threading.Tasks.Task<>)
            || r == typeof(System.Threading.Tasks.ValueTask) || r == typeof(System.Threading.Tasks.ValueTask<>)
            || r == typeof(IAsyncEnumerable<>);
    }

    // IAsyncDisposable.DisposeAsync has no token by contract.
    static IEnumerable<MethodInfo> AsyncMethods => PublicTypes.SelectMany(PublicMethods).Where(IsAsync).Where(m => m.Name != "DisposeAsync");

    [Test]
    public async Task EveryAsyncMethod_EndsWithAnOptionalCancellationToken()
    {
        var offenders = AsyncMethods
            .Where(m => m.GetParameters() is not [.., { ParameterType: var t, HasDefaultValue: true }] || t != typeof(CancellationToken))
            .Select(Describe);

        await Assert.That(offenders).IsEmpty();
    }

    [Test]
    public async Task NoAsyncMethod_HasAnOverloadThatOnlyOmitsTheToken()
    {
        var offenders =
            from m in AsyncMethods
            let parameters = m.GetParameters()
            where parameters is [.., { ParameterType: var t }] && t == typeof(CancellationToken)
            let withoutToken = Signature(parameters[..^1])
            from other in PublicMethods(m.DeclaringType!)
            where other != m && other.Name == m.Name
                && other.GetGenericArguments().Length == m.GetGenericArguments().Length
                && Signature(other.GetParameters()) == withoutToken
            select Describe(m);

        await Assert.That(offenders).IsEmpty();
    }

    static readonly string[] ReadMethods = ["AsEnumerable", "Single", "AsMultiResultSet", "AsScalar", "AsNonQuery", "AsReader"];

    [Test]
    public async Task EveryReadMethod_HasASyncAndAnAsyncForm()
    {
        var methods = PublicMethods(typeof(CommandBuilder)).ToList();
        string Key(MethodInfo m, string name) => $"{name}`{m.GetGenericArguments().Length}({Signature(m.GetParameters().Where(p => p.ParameterType != typeof(CancellationToken)))}) where {Constraints(m)}";

        var sync = methods.Where(m => ReadMethods.Contains(m.Name)).Select(m => Key(m, m.Name)).ToHashSet();
        var async = methods.Where(m => m.Name.EndsWith("Async") && ReadMethods.Contains(m.Name[..^5])).Select(m => Key(m, m.Name[..^5])).ToHashSet();

        await Assert.That(sync.Except(async).Select(k => "no async form for " + k)).IsEmpty();
        await Assert.That(async.Except(sync).Select(k => "no sync form for " + k)).IsEmpty();
        await Assert.That(sync).IsNotEmpty();
    }

    static string Signature(IEnumerable<ParameterInfo> parameters) => string.Join(", ", parameters.Select(p => p.ParameterType.ToString()));

    static string Constraints(MethodInfo m) => string.Join("; ", m.GetGenericArguments()
        .Select(a => $"{a.Name}: {string.Join(", ", a.GetGenericParameterConstraints().Select(c => c.ToString()))}"));

    static string Describe(MethodInfo m) => $"{m.DeclaringType!.FullName}.{m.Name}({Signature(m.GetParameters())})";
}

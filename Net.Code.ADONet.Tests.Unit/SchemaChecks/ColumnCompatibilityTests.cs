#nullable enable

using System;
using System.Collections.Generic;

namespace Net.Code.ADONet.Tests.Unit.SchemaChecks;

/// <summary>
/// Which field types (as the provider reports them) can be read into which property types.
/// </summary>
public class ColumnCompatibilityTests
{
    enum Color { Red = 1 }

    sealed class Unknown { }

    static readonly Type[] Numeric = [typeof(byte), typeof(sbyte), typeof(short), typeof(ushort), typeof(int), typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal)];
    static readonly Type[] Text = [typeof(string), typeof(char)];
    static readonly Type[] DateAndTime = [typeof(DateTime), typeof(DateTimeOffset), typeof(DateOnly), typeof(TimeOnly), typeof(TimeSpan)];

    static IEnumerable<(Type Field, Type Property)> Within(Type[] category)
    {
        foreach (var f in category)
            foreach (var p in category)
                yield return (f, p);
    }

    public static TheoryData<Type, Type> Compatible()
    {
        var data = new TheoryData<Type, Type>();
        void Add(IEnumerable<(Type, Type)> pairs) { foreach (var (f, p) in pairs) data.Add(f, p); }
        // within a category
        Add(Within(Numeric));
        Add(Within(Text));
        Add(Within(DateAndTime));
        data.Add(typeof(bool), typeof(bool));
        data.Add(typeof(byte[]), typeof(byte[]));
        data.Add(typeof(Guid), typeof(Guid));
        // numeric to bool and enum; bool to numeric
        foreach (var n in Numeric) { data.Add(n, typeof(bool)); data.Add(n, typeof(Color)); data.Add(typeof(bool), n); }
        // binary to Guid (Oracle RAW(16), MySQL BINARY(16))
        data.Add(typeof(byte[]), typeof(Guid));
        // text to enum, Guid and date/time (text to char is within Text; xUnit ran the duplicate row once)
        data.Add(typeof(string), typeof(Color));
        data.Add(typeof(string), typeof(Guid));
        foreach (var d in DateAndTime) data.Add(typeof(string), d);
        // field types outside the categories, and property types outside them
        data.Add(typeof(Unknown), typeof(int));
        data.Add(typeof(object), typeof(string));
        data.Add(typeof(int), typeof(object));
        data.Add(typeof(string), typeof(IEnumerable<byte>));
        return data;
    }

    public static TheoryData<Type, Type> Incompatible() => new()
    {
        { typeof(string), typeof(decimal) },
        { typeof(string), typeof(int) },
        { typeof(string), typeof(bool) },
        { typeof(string), typeof(byte[]) },
        { typeof(int), typeof(string) },
        { typeof(int), typeof(DateTime) },
        { typeof(int), typeof(Guid) },
        { typeof(DateTime), typeof(int) },
        { typeof(DateTime), typeof(string) },
        { typeof(bool), typeof(string) },
        { typeof(bool), typeof(Color) },
        { typeof(byte[]), typeof(string) },
        { typeof(byte[]), typeof(int) },
        { typeof(Guid), typeof(string) },
        { typeof(Guid), typeof(byte[]) },
        { typeof(double), typeof(TimeSpan) },
    };

    [Test]
    [MethodDataSource(nameof(Compatible))]
    public async Task Compatible_FieldAndPropertyType(Type field, Type property)
    {
        await Assert.That(MappingValidation.IsCompatible(field, property)).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(Incompatible))]
    public async Task Incompatible_FieldAndPropertyType(Type field, Type property)
    {
        await Assert.That(MappingValidation.IsCompatible(field, property)).IsFalse();
    }

    [Test]
    public async Task NullableProperty_IsComparedByItsUnderlyingType()
    {
        await Assert.That(MappingValidation.IsCompatible(typeof(long), typeof(int?))).IsTrue();
        await Assert.That(MappingValidation.IsCompatible(typeof(string), typeof(int?))).IsFalse();
    }
}

namespace Net.Code.ADONet;

/// <summary>
/// Checks a result's columns against the columns a type maps, before the first row. Uses only the reader's
/// names and field types and the given column metadata: no reflection, so it is AOT-safe.
/// </summary>
internal static class MappingValidation
{
    private enum Category { Unknown, Numeric, Text, DateAndTime, Boolean, Binary, Guid }

    /// <summary>
    /// Throws <see cref="MappingException"/> when a column in <paramref name="columns"/> is not in the result, or
    /// (when <paramref name="checkTypes"/> is set) its field type cannot be read into the property type.
    /// A reader without a result set (<c>FieldCount</c> 0) is not checked: there are no rows to read.
    /// </summary>
    /// <param name="reader">the reader, positioned before the first row of the result set</param>
    /// <param name="targetType">the type the rows are read into</param>
    /// <param name="columns">the columns the type maps</param>
    /// <param name="checkTypes">whether field types are checked (not for SQLite)</param>
    /// <param name="commandText">the command text, for the message</param>
    /// <param name="fromDb">
    /// for the reflection mapping: the convention's FromDb, which matches a column by its .NET name after an
    /// exact and a case-insensitive match failed
    /// </param>
    internal static void Check(IDataRecord reader, Type targetType, IReadOnlyList<MappedColumn> columns, bool checkTypes, string? commandText, Func<string, string>? fromDb = null)
    {
        var fieldCount = reader.FieldCount;
        if (fieldCount == 0)
            return;

        // first occurrence wins, as with GetOrdinal; results can repeat names (joins) or have empty ones
        var names = new string[fieldCount];
        var exact = new Dictionary<string, int>(fieldCount, StringComparer.Ordinal);
        var ignoreCase = new Dictionary<string, int>(fieldCount, StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < fieldCount; i++)
        {
            names[i] = reader.GetName(i) ?? string.Empty;
            exact.TryAdd(names[i], i);
            ignoreCase.TryAdd(names[i], i);
        }

        var mapped = new bool[fieldCount];
        List<string>? missing = null;
        List<ColumnTypeMismatch>? mismatches = null;
        foreach (var column in columns)
        {
            var ordinal = Find(column.Name);
            if (ordinal < 0)
            {
                (missing ??= []).Add(column.Name);
                continue;
            }
            mapped[ordinal] = true;
            if (checkTypes && FieldType(reader, ordinal) is { } fieldType && !IsCompatible(fieldType, column.Type))
                (mismatches ??= []).Add(new(names[ordinal], fieldType, Nullable.GetUnderlyingType(column.Type) ?? column.Type));
        }

        if (missing is null && mismatches is null)
            return;

        var unmapped = names.Where((name, i) => !mapped[i] && name.Length > 0).ToList();
        throw new MappingException(targetType, missing ?? [], mismatches ?? [], unmapped, commandText);

        int Find(string name)
        {
            if (exact.TryGetValue(name, out var i) || ignoreCase.TryGetValue(name, out i))
                return i;
            if (fromDb is not null)
            {
                var dotnetName = fromDb(name);
                for (i = 0; i < names.Length; i++)
                {
                    if (string.Equals(fromDb(names[i]), dotnetName, StringComparison.OrdinalIgnoreCase))
                        return i;
                }
            }
            return -1;
        }
    }

    // Some providers might not report a field type before the first row: then the type is unknown, and compatible.
    private static Type? FieldType(IDataRecord reader, int ordinal)
    {
        try
        {
            return reader.GetFieldType(ordinal);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Whether a field of type <paramref name="fieldType"/> can be read into a property of type
    /// <paramref name="propertyType"/>: both in the same category, or one of the conversions that providers or
    /// <see cref="DataRecordGetterExtensions"/> make. Types outside the known categories are compatible.
    /// </summary>
    internal static bool IsCompatible(Type fieldType, Type propertyType)
    {
        propertyType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
        var field = CategoryOf(fieldType);
        if (field == Category.Unknown)
            return true;
        if (propertyType.IsEnum)
            return field is Category.Numeric or Category.Text;
        var property = CategoryOf(propertyType);
        if (property == Category.Unknown || property == field)
            return true;
        return (field, property) switch
        {
            (Category.Numeric, Category.Boolean) => true,
            (Category.Boolean, Category.Numeric) => true,
            (Category.Binary, Category.Guid) => true,
            (Category.Text, Category.Guid or Category.DateAndTime) => true,
            _ => false
        };
    }

    private static Category CategoryOf(Type type)
    {
        if (type.IsEnum)
            return Category.Unknown;
        if (type == typeof(byte[]))
            return Category.Binary;
        if (type == typeof(Guid))
            return Category.Guid;
        if (type == typeof(DateTimeOffset) || type == typeof(DateOnly) || type == typeof(TimeOnly) || type == typeof(TimeSpan))
            return Category.DateAndTime;
        if (type == typeof(Half) || type == typeof(Int128) || type == typeof(UInt128))
            return Category.Numeric;
        return Type.GetTypeCode(type) switch
        {
            TypeCode.Byte or TypeCode.SByte or TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32
                or TypeCode.Int64 or TypeCode.UInt64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal => Category.Numeric,
            TypeCode.String or TypeCode.Char => Category.Text,
            TypeCode.DateTime => Category.DateAndTime,
            TypeCode.Boolean => Category.Boolean,
            _ => Category.Unknown
        };
    }

    /// <summary>The C# name of a type, for messages: int, string, byte[], decimal, Guid, DateTime.</summary>
    internal static string DisplayName(Type type) => type == typeof(byte[]) ? "byte[]" : (type.IsEnum ? TypeCode.Object : Type.GetTypeCode(type)) switch
    {
        TypeCode.Boolean => "bool",
        TypeCode.Byte => "byte",
        TypeCode.SByte => "sbyte",
        TypeCode.Char => "char",
        TypeCode.Int16 => "short",
        TypeCode.UInt16 => "ushort",
        TypeCode.Int32 => "int",
        TypeCode.UInt32 => "uint",
        TypeCode.Int64 => "long",
        TypeCode.UInt64 => "ulong",
        TypeCode.Single => "float",
        TypeCode.Double => "double",
        TypeCode.Decimal => "decimal",
        TypeCode.String => "string",
        _ => type.Name
    };
}

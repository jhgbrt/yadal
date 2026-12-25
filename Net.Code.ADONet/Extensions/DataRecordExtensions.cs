using System.Diagnostics.CodeAnalysis;

namespace Net.Code.ADONet;

internal static class DataRecordExtensions
{
    private record struct Setter<T>(int FieldIndex, Action<T, object?> SetValue);

    extension(IDataReader reader)
    {
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        private List<Setter<T>> GetSetters<T>(DbConfig config)
        {
            var convention = config.MappingConvention;
            var setters = FastReflection<T>.Instance.GetSettersForType(convention);
            var settersIgnoreCase = FastReflection<T>.Instance.GetSettersForTypeIgnoreCase(convention);
            // last resort: compare .NET names, with the convention's FromDb applied to both sides
            var settersByName = new Dictionary<string, Action<T, object?>>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in setters)
                settersByName.TryAdd(convention.FromDb(s.Key), s.Value);

            var list = new List<Setter<T>>(reader.FieldCount);
            for (var i = 0; i < reader.FieldCount; i++)
            {
                var columnName = reader.GetName(i);
                // exact match first; then case-insensitive, like the record constructor path
                // and the source generated mappers; then by .NET name through FromDb
                if (setters.TryGetValue(columnName, out var setter)
                    || settersIgnoreCase.TryGetValue(columnName, out setter)
                    || settersByName.TryGetValue(convention.FromDb(columnName), out setter))
                {
                    list.Add(new(i, setter));
                }
            }
            return list;
        }

        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        internal Func<IDataRecord, T> GetMapper<T>(DbConfig config, string? commandText = null)
        {
            var type = typeof(T);
            var properties = type.GetProperties();

            // convention: if there is only a constructor with parameters for all properties
            // assume basic 'record-like' class
            var constructors = type.GetConstructors();
            var constructor = constructors.Length == 1 ? constructors.SingleOrDefault(c => c.Parameters().SequenceEqual(properties.Select(p => (p.Name, p.PropertyType)))) : null;

            // the same check as for generated mappers: the columns of the constructor parameters, or of the
            // properties that are set (public getter and setter: the ones the CRUD helpers select)
            var mappedProperties = constructor is null ? properties.Where(p => TypeExtensions.IsReadable(p) && TypeExtensions.IsWritable(p)) : properties;
            var columns = mappedProperties
                .Select(p => new MappedColumn(
                    p.GetColumnName(config.MappingConvention),
                    Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType,
                    !p.PropertyType.IsValueType || Nullable.GetUnderlyingType(p.PropertyType) is not null))
                .ToList();
            MappingValidation.Check(reader, type, columns, config.CheckColumnTypes, commandText, config.MappingConvention.FromDb);

            if (constructor == null)
            {
                var setterMap = reader.GetSetters<T>(config);
                var defaultConstructor = type.GetConstructor([]);
                return record =>
                {
                    var item = (T)(defaultConstructor ?? throw new InvalidOperationException(
                        $"Cannot map to {type}: it needs a public parameterless constructor, or a single constructor with a parameter for each property")).Invoke(null);
                    foreach (var setter in setterMap)
                    {
                        var val = DBNullHelper.FromDb(record.GetValue(setter.FieldIndex));
                        try
                        {
                            setter.SetValue(item, val);
                        }
                        catch (NullReferenceException) when (val is null)
                        {
                            throw NullMapping.NotNullable(record.GetName(setter.FieldIndex), type);
                        }
                    }
                    return item;
                };
            }
            else
            {
                // resolve column ordinals and per-parameter converters once, not for every row
                var ordinals = properties.Select(p => reader.GetColumnOrdinal(p, type, config.MappingConvention)).ToArray();
                var parameters = constructor.GetParameters();
                var converters = parameters.Select(p => CreateConverter(p.ParameterType)).ToArray();
                // a NULL for a non-nullable value type parameter is an error, as it is for a property setter
                var notNullable = parameters.Select(p => p.ParameterType.IsValueType && Nullable.GetUnderlyingType(p.ParameterType) is null).ToArray();
                return record =>
                {
                    var values = new object?[ordinals.Length];
                    for (var i = 0; i < ordinals.Length; i++)
                    {
                        var value = DBNullHelper.FromDb(record.GetValue(ordinals[i]));
                        if (value is null && notNullable[i])
                            throw NullMapping.NotNullable(record.GetName(ordinals[i]), type);
                        values[i] = converters[i](value);
                    }
                    return (T)constructor.Invoke(values);
                };
            }
        }
    }

    extension(IDataRecord reader)
    {
        // The column for a constructor parameter: by the name the mapping convention gives the property
        // (the provider's GetOrdinal falls back to a case-insensitive match), else by comparing the
        // .NET names that the convention's FromDb gives the columns.
        private int GetColumnOrdinal(PropertyInfo property, Type type, MappingConvention convention)
        {
            var columnName = property.GetColumnName(convention);
            foreach (var comparison in (StringComparison[])[StringComparison.Ordinal, StringComparison.OrdinalIgnoreCase])
            {
                for (var i = 0; i < reader.FieldCount; i++)
                {
                    if (string.Equals(reader.GetName(i), columnName, comparison))
                        return i;
                }
            }
            var name = convention.FromDb(columnName);
            for (var i = 0; i < reader.FieldCount; i++)
            {
                if (string.Equals(convention.FromDb(reader.GetName(i)), name, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            throw new InvalidOperationException(
                $"Cannot map to {type}: the result has no column '{columnName}' for the constructor parameter '{property.Name}'. "
                + "Every parameter of the constructor needs a column; alias the column in the query, or map to a class with settable properties.");
        }
    }

    extension(ConstructorInfo constructor)
    {
        private IEnumerable<(string name, Type type)> Parameters() => constructor.GetParameters().Select(p => (p.Name ?? string.Empty, p.ParameterType));
    }

    private static readonly MethodInfo CreateConverterMethod = typeof(DataRecordExtensions).GetMethod(nameof(CreateConverterFor), BindingFlags.NonPublic | BindingFlags.Static)!;

    [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
    [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
    private static Func<object?, object?> CreateConverter(Type type)
        => (Func<object?, object?>)CreateConverterMethod.MakeGenericMethod(type).Invoke(null, null)!;

    // - null (DBNull) is passed through unchanged; the mapper has already rejected it for
    //   non-nullable value type parameters.
    // - values already assignable to the parameter type are passed through as-is (e.g. a Guid for
    //   an object parameter, a byte[] for an IEnumerable<byte> parameter).
    // - anything else is converted with the same semantics as the property setter path.
    private static Func<object?, object?> CreateConverterFor<TValue>() => value => value switch
    {
        null => null,
        TValue t => t,
        _ => ConvertTo<TValue>.From(value)
    };

    extension(IDataRecord record)
    {
        /// <summary>
        /// Get a value from an IDataRecord by column name. This method supports all types,
        /// as long as the DbType is convertible to the CLR Type passed as a generic argument.
        /// Also handles conversion from DbNull to null, including nullable types.
        /// </summary>
        public TResult? Get<TResult>(string name) => record.Get<TResult>(record.GetOrdinal(name));

        /// <summary>
        /// Get a value from an IDataRecord by index. This method supports all types,
        /// as long as the DbType is convertible to the CLR Type passed as a generic argument.
        /// Also handles conversion from DbNull to null, including nullable types.
        /// </summary>
        public TResult? Get<TResult>(int c) => ConvertTo<TResult>.From(record[c]);
    }
}

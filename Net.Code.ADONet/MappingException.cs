namespace Net.Code.ADONet;

/// <summary>
/// The columns of a result do not match the type it is read into: a column the type maps is missing, or its
/// field type cannot be read into the property. Thrown before the first row of the result set, with every
/// problem at once.
/// </summary>
public sealed class MappingException : InvalidOperationException
{
    internal MappingException(
        Type targetType,
        IReadOnlyList<string> missingColumns,
        IReadOnlyList<ColumnTypeMismatch> typeMismatches,
        IReadOnlyList<string> unmappedColumns,
        string? commandText)
        : base(FormatMessage(targetType, missingColumns, typeMismatches, unmappedColumns, commandText))
    {
        TargetType = targetType;
        MissingColumns = missingColumns;
        TypeMismatches = typeMismatches;
        UnmappedColumns = unmappedColumns;
        CommandText = commandText;
    }

    /// <summary>The type the result was read into.</summary>
    public Type TargetType { get; }

    /// <summary>The columns the type maps that are not in the result.</summary>
    public IReadOnlyList<string> MissingColumns { get; }

    /// <summary>The columns whose field type cannot be read into the property type.</summary>
    public IReadOnlyList<ColumnTypeMismatch> TypeMismatches { get; }

    /// <summary>The result's columns that the type does not map. Not an error, but often a typo.</summary>
    public IReadOnlyList<string> UnmappedColumns { get; }

    /// <summary>The command text. Parameter values are not included.</summary>
    public string? CommandText { get; }

    private static string FormatMessage(
        Type targetType,
        IReadOnlyList<string> missingColumns,
        IReadOnlyList<ColumnTypeMismatch> typeMismatches,
        IReadOnlyList<string> unmappedColumns,
        string? commandText)
    {
        var sb = new StringBuilder();
        sb.Append("The result does not match ").Append(targetType.Name).Append(':');
        foreach (var column in missingColumns)
            sb.AppendLine().Append("- column '").Append(column).Append("' is missing");
        foreach (var m in typeMismatches)
            sb.AppendLine().Append("- column '").Append(m.Column).Append("' is ").Append(MappingValidation.DisplayName(m.FieldType))
              .Append(", which cannot be read into ").Append(MappingValidation.DisplayName(m.PropertyType));
        if (unmappedColumns.Count > 0)
            sb.AppendLine().Append("Result columns that ").Append(targetType.Name).Append(" does not map: ")
              .Append(string.Join(", ", unmappedColumns.Select(c => $"'{c}'"))).Append('.');
        sb.AppendLine().Append("Command: ").Append(commandText);
        return sb.ToString();
    }
}

/// <summary>
/// A column whose field type, as the provider reports it, cannot be read into the property it maps to.
/// </summary>
/// <param name="Column">The column name.</param>
/// <param name="FieldType">The field type the provider reports for the column.</param>
/// <param name="PropertyType">The property type, without <see cref="Nullable{T}"/>.</param>
public sealed record ColumnTypeMismatch(string Column, Type FieldType, Type PropertyType);

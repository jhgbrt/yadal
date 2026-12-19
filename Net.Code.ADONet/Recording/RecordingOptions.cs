namespace Net.Code.ADONet;

/// <summary>
/// Options for a <see cref="CommandRecording"/>. They only affect <see cref="CommandRecording.ToText"/>;
/// <see cref="CommandRecording.Commands"/> always holds the real values.
/// </summary>
public sealed class RecordingOptions
{
    /// <summary>
    /// When false, every parameter value and scalar result is written as <c>?</c>. Default true.
    /// When false, <see cref="ReplaceValue"/> is not called.
    /// </summary>
    public bool IncludeValues { get; init; } = true;

    /// <summary>
    /// Replaces the text of a parameter value or of a scalar result, for generated keys, timestamps and secrets.
    /// It is called with the entry and the parameter name, or with <c>null</c> as name for the scalar result of the
    /// entry. Return the text to write, or <c>null</c> to write the value as usual. For a batch, it is called for
    /// the parameter in every parameter set.
    /// </summary>
    public Func<RecordedCommand, string?, string?>? ReplaceValue { get; init; }
}

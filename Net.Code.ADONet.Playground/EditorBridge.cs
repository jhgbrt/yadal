using Microsoft.JSInterop;

namespace Net.Code.ADONet.Playground;

/// <summary>What the editor (<c>wwwroot/js/editor.js</c>) calls in .NET: the code changed, or the reader pressed Ctrl+Enter.</summary>
public sealed class EditorBridge(Func<string, Task> textChanged, Func<Task> run)
{
    [JSInvokable]
    public Task TextChanged(string code) => textChanged(code);

    [JSInvokable]
    public Task Run() => run();
}

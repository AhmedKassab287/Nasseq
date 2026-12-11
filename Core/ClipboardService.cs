using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Windows.ApplicationModel.DataTransfer;

namespace WinUI.Core;

/// <summary>
/// Lightweight O(1)-polled clipboard history tracker storing the last 5 copied text items.
/// </summary>
internal sealed class ClipboardService
{
    private const int MaxItems = 5;
    private readonly List<string> _history = [];
    private uint _lastSeq;

    public IReadOnlyList<string> Items => _history;

    public async Task<bool> PollAsync(DispatcherQueue dispatcher)
    {
        uint seq = NativeMethods.GetClipboardSequenceNumber();
        if (seq == _lastSeq)
            return false;

        _lastSeq = seq;
        var tcs = new TaskCompletionSource<bool>();
        dispatcher.TryEnqueue(async () =>
        {
            try
            {
                DataPackageView view = Clipboard.GetContent();
                if (view.Contains(StandardDataFormats.Text))
                {
                    string text = (await view.GetTextAsync()).Trim();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        if (text.Length > 260)
                            text = text[..260];

                        _history.RemoveAll(s => string.Equals(s, text, StringComparison.Ordinal));
                        _history.Insert(0, text);
                        if (_history.Count > MaxItems)
                            _history.RemoveAt(_history.Count - 1);

                        tcs.TrySetResult(true);
                        return;
                    }
                }
            }
            catch
            {
                // Clipboard may be briefly locked by another process.
            }
            tcs.TrySetResult(false);
        });

        return await tcs.Task;
    }

    public static void CopyToClipboard(string text)
    {
        try
        {
            var pkg = new DataPackage();
            pkg.SetText(text);
            Clipboard.SetContent(pkg);
            Clipboard.Flush();
        }
        catch { }
    }
}

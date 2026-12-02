using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace YtecStickyNote;

internal static class NoteDialog
{
    public static MessageBoxResult Show(string text, string caption, MessageBoxButton buttons,
        MessageBoxImage icon, MessageBoxResult defaultResult = MessageBoxResult.None) =>
        Show(null, text, caption, buttons, icon, defaultResult);

    public static MessageBoxResult Show(Window? owner, string text, string caption, MessageBoxButton buttons,
        MessageBoxImage icon, MessageBoxResult defaultResult = MessageBoxResult.None)
    {
        var handle = owner is null ? GetActiveWindow() : new WindowInteropHelper(owner).Handle;
        // Cancel is the second button in OK/Cancel, as is No in Yes/No.
        const uint defaultSecondButton = 0x100;
        uint flags = (uint)buttons | (uint)icon;
        if (defaultResult is MessageBoxResult.Cancel or MessageBoxResult.No) flags |= defaultSecondButton;

        ComponentDispatcher.PushModal();
        try
        {
            var result = MessageBoxExW(handle, text, caption, flags, (ushort)(UiLanguage.IsEnglish ? 0x0409 : 0x0411));
            if (result != 0) return (MessageBoxResult)result;
        }
        finally { ComponentDispatcher.PopModal(); }

        return owner is null ? MessageBox.Show(text, caption, buttons, icon, defaultResult)
            : MessageBox.Show(owner, text, caption, buttons, icon, defaultResult);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MessageBoxExW(IntPtr owner, string text, string caption, uint type, ushort language);

    [DllImport("user32.dll")]
    private static extern IntPtr GetActiveWindow();
}

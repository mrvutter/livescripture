using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace LiveScripture;

/// <summary>
/// The window on the projector / stage screen.
/// - Placed on an exact screen in real pixels (not "maximise wherever the window happens to be").
/// - Never takes keyboard focus, never shows in the taskbar or Alt+Tab, clicks pass straight through it.
/// - Keeps itself above other "always on top" windows such as presentation software's live output,
///   re-checking 4 times a second and the instant another program comes to the front.
/// </summary>
public partial class OutputWindow : Window
{
    private IntPtr _hwnd;
    private Native.RECT _target;
    private bool _hasTarget;
    private readonly DispatcherTimer _guard = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private Native.WinEventProc? _winEventProc; // kept in a field so the GC cannot collect the callback
    private IntPtr _hook;

    public bool KeepOnTop { get; set; } = true;

    /// <summary>How many times we had to push the verse back on top (shown to the operator).</summary>
    public int ReassertCount { get; private set; }

    public OutputWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            Native.ApplyExStyle(_hwnd, Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW | Native.WS_EX_TRANSPARENT);
            _winEventProc = (_, _, _, _, _, _, _) => { if (IsVisible) EnforceTop(); };
            _hook = Native.SetWinEventHook(Native.EVENT_SYSTEM_FOREGROUND, Native.EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero, _winEventProc, 0, 0, Native.WINEVENT_OUTOFCONTEXT);
        };
        // Moving onto a screen with different scaling makes Windows resize us; put it back exactly.
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Place, DispatcherPriority.Background);
        _guard.Tick += (_, _) => Guard();
        Closed += (_, _) => { _guard.Stop(); if (_hook != IntPtr.Zero) Native.UnhookWinEvent(_hook); };
    }

    internal void SetTarget(Native.RECT rect)
    {
        _target = rect;
        _hasTarget = true;
        if (_hwnd == IntPtr.Zero) new WindowInteropHelper(this).EnsureHandle();
        Place();
    }

    public void ShowOutput()
    {
        if (_hwnd == IntPtr.Zero) new WindowInteropHelper(this).EnsureHandle();
        Place();
        Show();
        Place();
        EnforceTop();
        _guard.Start();
    }

    public void HideOutput()
    {
        _guard.Stop();
        Hide();
    }

    private void Place()
    {
        if (_hwnd == IntPtr.Zero || !_hasTarget) return;
        Topmost = KeepOnTop;
        Native.SetWindowPos(_hwnd, KeepOnTop ? Native.HWND_TOPMOST : IntPtr.Zero,
            _target.Left, _target.Top, _target.Width, _target.Height,
            Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER | (KeepOnTop ? 0 : Native.SWP_NOZORDER));
    }

    private void Guard()
    {
        if (!IsVisible || _hwnd == IntPtr.Zero) return;
        if (Native.GetWindowRect(_hwnd, out var now) && !now.SameAs(_target)) Place();
        EnforceTop();
    }

    private void EnforceTop()
    {
        if (!KeepOnTop || _hwnd == IntPtr.Zero) return;
        if (!Native.IsCovered(_hwnd)) return;
        Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0,
            Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
        ReassertCount++;
    }

    /// <summary>Puts a verse on the projector view: full screen, or a band across the bottom.</summary>
    /// <summary>Draws a verse slide; the Slide keeps the projector's shape so nothing is squashed.</summary>
    public void ShowSlide(SlideStyle style, bool lowerThird, string reference, IReadOnlyList<(int Num, string Text)> verses)
    {
        if (_target.Right > _target.Left && _target.Bottom > _target.Top)
            Slide.SetAspect(_target.Right - _target.Left, _target.Bottom - _target.Top);
        Slide.Show(style, lowerThird, reference, verses);
    }
}

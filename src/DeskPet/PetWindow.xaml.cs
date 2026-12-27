using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using PetCore;

namespace DeskPet;

public partial class PetWindow : Window
{
    /// <summary>Room around the sprite for the bubble and the bounce, on every side.</summary>
    private const double SideRoom = 190, VerticalRoom = 84, Gap = 6;
    /// <summary>How long a finished chat is celebrated before the pet settles into its idle pose.</summary>
    private static readonly TimeSpan CelebrateFor = TimeSpan.FromSeconds(8);
    /// <summary>How long a hidden pet shows itself after a menu change such as a new size.</summary>
    private static readonly TimeSpan PeekFor = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan NudgeEvery = TimeSpan.FromSeconds(12);

    private readonly SessionStore _store = new();
    private readonly DispatcherTimer _frames = new(DispatcherPriority.Render);
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(500) };

    private readonly DispatcherTimer _walk = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Follower _follower = new();
    private long _lastStep;

    private Character _character;
    private PetState _shown = PetState.Idle;
    private Clip _clip;
    private int _frame;
    private DateTime _nextNudge;
    private string? _notice;
    private DateTime _noticeUntil;
    private DateTime _peekUntil;

    /// <summary>While set, the pet stays out of sight and silent, but keeps track of the chats.</summary>
    public DateTime? SnoozedUntil { get; private set; }
    private IntPtr _hwnd;

    private bool _pressed, _dragging;
    private Native.Point _pressAt, _footAtPress, _foot;

    public Settings Settings { get; }

    public PetWindow(Settings settings)
    {
        Settings = settings;
        InitializeComponent();
        _character = LoadOrDefault(settings.Character);
        _clip = _character.For(PetState.Idle);

        _frames.Tick += (_, _) => { _frame = _frame + 1 < _clip.Frames.Count ? _frame + 1 : _clip.LoopFrom; Sprite.Source = _clip.Frames[_frame]; };
        _walk.Tick += (_, _) => Walk();
        _tick.Tick += (_, _) => Tick();
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Arrange);
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        Closed += (_, _) => SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;

        Pet.MouseLeftButtonDown += OnPress;
        Pet.MouseMove += OnDrag;
        Pet.MouseLeftButtonUp += OnRelease;
        Pet.LostMouseCapture += (_, _) => _pressed = false;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        Native.MakePassive(_hwnd);
        Native.HideFromCapture(_hwnd, Settings.HideFromCapture);
        if (Settings is { X: { } x, Y: { } y }) _foot = new Native.Point { X = x, Y = y };
        else _foot = DefaultSpot();
        PlaceFollower();
        Arrange();
        Play(PetState.Idle);
    }

    /// <summary>Gets ready to receive events without showing anything yet.</summary>
    public void Start()
    {
        new WindowInteropHelper(this).EnsureHandle();
        _tick.Start();
        Refresh();
    }

    // ---- Events ----

    public void Receive(PetMessage message)
    {
        var alert = _store.Apply(message, DateTime.Now);
        Refresh();
        if (alert is not null && SnoozedUntil is null) Announce(alert);
    }

    private void Announce(PetSession alert)
    {
        _nextNudge = DateTime.Now + NudgeEvery;
        Bounce();
        Arrange(); // back on top of anything that covered it
        var window = Desktop.FindWindow(alert.Origin, alert.Cwd);
        var alreadyLooking = window != 0 && window == Native.GetForegroundWindow();
        if (!Settings.Muted && !alreadyLooking) Sounds.Play(alert.State);
    }

    private void Tick()
    {
        _store.Expire(DateTime.Now);
        if (SnoozedUntil <= DateTime.Now) Wake();
        Refresh();
        if (SnoozedUntil is null && _shown == PetState.NeedsInput && DateTime.Now >= _nextNudge)
        {
            _nextNudge = DateTime.Now + NudgeEvery;
            Bounce();
        }
    }

    private void Refresh()
    {
        var current = _store.Current;
        var state = current?.State ?? PetState.Idle;
        // A finished chat stays up until it is clicked, but nobody wants confetti for an hour.
        var pose = state == PetState.Finished && DateTime.Now - current!.Since >= CelebrateFor ? PetState.Idle : state;
        if (pose != _shown) Play(pose);

        if (_notice is not null && DateTime.Now >= _noticeUntil) _notice = null;
        var text = current is null || state == PetState.Working ? null : Describe(current);
        ShowBubble(text ?? _notice);

        var count = _store.ActiveCount;
        BadgeText.Text = count.ToString();
        Badge.Visibility = count > 1 ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetHelpText(Pet, text ?? state.ToString());

        var wanted = SnoozedUntil is null && (current is not null || Settings.ShowWhenIdle || _notice is not null || _pressed);
        SetShown(wanted || DateTime.Now < _peekUntil);
    }

    private void SetShown(bool show)
    {
        if (show == IsVisible) return;
        if (show)
        {
            Show();
            Native.HideFromCapture(_hwnd, Settings.HideFromCapture);
            Play(_shown);
            Arrange();
            if (Settings.FollowCursor) StartWalking();
        }
        else
        {
            _walk.Stop();
            _frames.Stop();
            Hide();
        }
    }

    private void Peek()
    {
        _peekUntil = DateTime.Now + PeekFor;
        Refresh();
        Arrange();
    }

    private static string Describe(PetSession s)
    {
        var who = s.Source.Length > 0 ? char.ToUpperInvariant(s.Source[0]) + s.Source[1..] : "Something";
        var what = s.State switch
        {
            PetState.NeedsInput => "needs you",
            PetState.Failed => "hit a problem",
            _ => "finished",
        };
        return s.ProjectName.Length > 0 ? $"{who} {what} in {s.ProjectName}" : $"{who} {what}";
    }

    private void Click()
    {
        _peekUntil = default;
        if (_store.Current is null && _notice is not null) { _notice = null; Refresh(); return; }
        var session = _store.Acknowledge();
        if (session is null) { Refresh(); Bounce(); return; }
        var window = Desktop.FindWindow(session.Origin, session.Cwd);
        if (window != 0) { Native.BringForward(window); Refresh(); }
        else Notice(session.ProjectName.Length > 0 ? $"Can't find the window for {session.ProjectName}" : "Can't find that window");
    }

    private void Notice(string text)
    {
        _notice = text;
        _noticeUntil = DateTime.Now.AddSeconds(4);
        Refresh();
    }

    // ---- Drawing ----

    private void Play(PetState state)
    {
        _shown = state;
        _clip = _character.For(state);
        _frame = 0;
        Sprite.Source = _clip.Frames[0];
        _frames.Interval = TimeSpan.FromSeconds(1 / _clip.Fps);
        if (_clip.Frames.Count > 1) _frames.Start(); else _frames.Stop();
    }

    private void Bounce()
    {
        static DoubleAnimationUsingKeyFrames Keys(params (double At, double Value)[] keys)
        {
            var a = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            foreach (var (at, value) in keys)
                a.KeyFrames.Add(new EasingDoubleKeyFrame(value, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(at)), new SineEase { EasingMode = EasingMode.EaseInOut }));
            return a;
        }
        PetScale.BeginAnimation(ScaleTransform.ScaleXProperty, Keys((0, 1), (.12, 1.2), (.3, 1.3), (.5, 1.4), (.7, 1.25), (1, 1)));
        PetScale.BeginAnimation(ScaleTransform.ScaleYProperty, Keys((0, 1), (.12, .8), (.3, 1.4), (.5, 1.2), (.7, 1.3), (1, 1)));
        PetJump.BeginAnimation(TranslateTransform.YProperty, Keys((0, 0), (.12, 0), (.32, -30), (.5, 0), (.68, -14), (.85, 0)));
    }

    private void ShowBubble(string? text)
    {
        if (text is null) { Bubble.Visibility = Visibility.Collapsed; return; }
        if (Bubble.Visibility == Visibility.Visible && BubbleText.Text == text) return;
        BubbleText.Text = text;
        Bubble.Visibility = Visibility.Visible;
        PlaceBubble();
    }

    /// <summary>Above the pet and centred, unless the edge of the screen is in the way.</summary>
    private void PlaceBubble()
    {
        if (Bubble.Visibility != Visibility.Visible) return;
        Bubble.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = Bubble.DesiredSize;
        var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var bounds = Native.MonitorAt(_foot.X, _foot.Y - 1).Bounds;
        var windowLeft = _foot.X / dpi - Width / 2;
        var windowTop = _foot.Y / dpi - VerticalRoom - Pet.Height;

        var min = Math.Max(0, bounds.Left / dpi - windowLeft + 4);
        var max = Math.Min(Width, bounds.Right / dpi - windowLeft - 4) - size.Width;
        Canvas.SetLeft(Bubble, Math.Max(min, Math.Min((Width - size.Width) / 2, max)));

        var above = VerticalRoom - size.Height - Gap;
        Canvas.SetTop(Bubble, windowTop + above >= bounds.Top / dpi ? above : VerticalRoom + Pet.Height + Gap);
    }

    // ---- Position ----

    /// <summary>Sizes the window around the sprite and keeps the pet's feet at the saved spot.</summary>
    private void Arrange()
    {
        if (_hwnd == 0) return;
        var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        // Whole screen pixels per sprite pixel, so pixel art stays even at 125% or 150% scaling.
        var target = 40.0 * Settings.Size / _character.FrameHeight * dpi;
        var scale = (_character.Pixelated ? Math.Max(1, Math.Round(target)) : target) / dpi;
        RenderOptions.SetBitmapScalingMode(Sprite, _character.Pixelated ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);

        Pet.Width = _character.FrameWidth * scale;
        Pet.Height = _character.FrameHeight * scale;
        Width = Pet.Width + SideRoom * 2;
        Height = Pet.Height + VerticalRoom * 2;
        Canvas.SetLeft(Pet, SideRoom);
        Canvas.SetTop(Pet, VerticalRoom);

        if (!Settings.FollowCursor) // a follower may be halfway between two screens
        {
            var bounds = Native.MonitorAt(_foot.X, _foot.Y - 1).Bounds;
            var half = (int)(Pet.Width * dpi / 2);
            _foot.X = Math.Clamp(_foot.X, bounds.Left + half, Math.Max(bounds.Left + half, bounds.Right - half));
            _foot.Y = Math.Clamp(_foot.Y, bounds.Top + (int)(Pet.Height * dpi), bounds.Bottom);
        }
        MoveToFoot();
        PlaceBubble();
    }

    private void MoveToFoot()
    {
        var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        Native.MoveTopmost(_hwnd, (int)Math.Round(_foot.X - Width * dpi / 2), (int)Math.Round(_foot.Y - (VerticalRoom + Pet.Height) * dpi));
    }

    private void StartWalking()
    {
        PlaceFollower();
        _lastStep = Stopwatch.GetTimestamp();
        _walk.Start();
    }

    private double PetHeightPixels => Pet.Height * VisualTreeHelper.GetDpi(this).DpiScaleX;

    /// <summary>The follower tracks the pet's centre; everything else uses its feet.</summary>
    private void PlaceFollower()
    {
        if (_hwnd != 0 && !double.IsNaN(Pet.Height)) _follower.Place(_foot.X, _foot.Y - PetHeightPixels / 2);
    }

    private void Walk()
    {
        var seconds = Stopwatch.GetElapsedTime(_lastStep).TotalSeconds;
        _lastStep = Stopwatch.GetTimestamp();
        if (_pressed || !Native.GetCursorPos(out var cursor)) return;

        var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        double halfWidth = Pet.Width * dpi / 2, halfHeight = PetHeightPixels / 2;
        var screen = Native.MonitorAt(cursor.X, cursor.Y).Bounds;
        var near = Math.Max(halfWidth, halfHeight) + 45 * dpi;
        if (!_follower.Step(cursor.X, cursor.Y, near, near + 70 * dpi,
                (screen.Left + halfWidth, screen.Top + halfHeight, screen.Right - halfWidth, screen.Bottom - halfHeight), seconds)) return;
        _foot = new Native.Point { X = (int)Math.Round(_follower.X), Y = (int)Math.Round(_follower.Y + halfHeight) };
        MoveToFoot();
        PlaceBubble();
    }

    private static Native.Point DefaultSpot()
    {
        var work = Native.MonitorAt(0, 0).Work; // the main screen always contains 0,0
        return new Native.Point { X = work.Right - 100, Y = work.Bottom - 8 };
    }

    private void OnDisplayChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(Arrange);

    private void OnPress(object sender, MouseButtonEventArgs e)
    {
        Native.GetCursorPos(out _pressAt);
        _footAtPress = _foot;
        _dragging = false;
        _pressed = Pet.CaptureMouse();
    }

    private void OnDrag(object sender, MouseEventArgs e)
    {
        if (!_pressed) return;
        Native.GetCursorPos(out var now);
        int dx = now.X - _pressAt.X, dy = now.Y - _pressAt.Y;
        if (!_dragging && Math.Abs(dx) < 5 && Math.Abs(dy) < 5) return;
        _dragging = true;
        _foot = new Native.Point { X = _footAtPress.X + dx, Y = _footAtPress.Y + dy };
        MoveToFoot();
    }

    private void OnRelease(object sender, MouseButtonEventArgs e)
    {
        if (!_pressed) return;
        OnDrag(sender, e); // a fast flick can end before its last move arrives
        _pressed = false;
        Pet.ReleaseMouseCapture();
        if (!_dragging) { Click(); return; }
        Arrange();
        if (Settings.FollowCursor) { PlaceFollower(); return; }
        (Settings.X, Settings.Y) = (_foot.X, _foot.Y);
        Settings.Save();
    }

    // ---- Menu actions ----

    public void ResetPosition()
    {
        (Settings.X, Settings.Y) = (null, null);
        Settings.Save();
        _foot = DefaultSpot();
        PlaceFollower();
        Peek();
    }

    public void SetHideFromCapture(bool hide)
    {
        Settings.HideFromCapture = hide;
        Settings.Save();
        if (!Native.HideFromCapture(_hwnd, hide)) Notice("Windows couldn't change that setting");
    }

    public void SetFollowCursor(bool follow)
    {
        Settings.FollowCursor = follow;
        Settings.Save();
        if (follow) StartWalking();
        else
        {
            _walk.Stop();
            _foot = Settings is { X: { } x, Y: { } y } ? new Native.Point { X = x, Y = y } : DefaultSpot();
        }
        Peek();
        if (!IsVisible) _walk.Stop();
    }

    /// <summary>The chat on show, for the menu. Null when the pet is idle.</summary>
    public PetSession? CurrentChat => _store.Current;

    public void DismissChat()
    {
        _store.DismissCurrent();
        Refresh();
    }

    public void Snooze(TimeSpan time)
    {
        SnoozedUntil = DateTime.Now + time;
        _peekUntil = default;
        _notice = null;
        Refresh();
    }

    /// <summary>Ends a snooze and announces whatever is still waiting.</summary>
    public void Wake()
    {
        SnoozedUntil = null;
        Refresh();
        if (_store.Current is { State: not PetState.Working } waiting) Announce(waiting);
    }

    public void SetShowWhenIdle(bool show)
    {
        Settings.ShowWhenIdle = show;
        Settings.Save();
        _peekUntil = default;
        Refresh();
    }

    public void SetSize(int size)
    {
        Settings.Size = size;
        Settings.Save();
        Peek();
    }

    public void SetCharacter(string id)
    {
        try { _character = Character.Load(id); }
        catch (InvalidDataException e) { Notice(e.Message); return; }
        Settings.Character = id;
        Settings.Save();
        Play(_shown);
        Peek();
    }

    private Character LoadOrDefault(string id)
    {
        try { return Character.Load(id); }
        catch (InvalidDataException e)
        {
            _notice = e.Message;
            _noticeUntil = DateTime.Now.AddSeconds(8);
            return Character.Load("pip");
        }
    }
}

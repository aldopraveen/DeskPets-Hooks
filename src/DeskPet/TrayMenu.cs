using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;
using PetCore;
using Application = System.Windows.Application;

namespace DeskPet;

/// <summary>One menu, opened from the tray icon or by right-clicking the pet.</summary>
public sealed class TrayMenu : IDisposable
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "DeskPet";
    private readonly PetWindow _pet;
    private readonly NotifyIcon _icon;
    private readonly ContextMenuStrip _menu = new();

    public TrayMenu(PetWindow pet)
    {
        _pet = pet;
        _menu.Opening += (_, e) => { Build(); e.Cancel = false; };
        _menu.Opened += (_, _) => Native.HideFromCapture(_menu.Handle, _pet.Settings.HideFromCapture);
        _icon = new NotifyIcon { Text = "Desk Pet", Icon = DrawIcon(), ContextMenuStrip = _menu, Visible = true };
        pet.Pet.MouseRightButtonUp += (_, _) => { Build(); _menu.Show(Cursor.Position); };
    }

    private void Build()
    {
        _menu.Items.Clear();
        if (_pet.CurrentChat is { } chat)
            _menu.Items.Add(chat.ProjectName.Length > 0 ? $"Dismiss chat in {chat.ProjectName.Replace("&", "&&")}" : "Dismiss this chat", null, (_, _) => _pet.DismissChat());
        if (_pet.SnoozedUntil is { } until)
        {
            _menu.Items.Add(new ToolStripMenuItem($"Snoozed until {until:t}") { Enabled = false });
            _menu.Items.Add("Wake up now", null, (_, _) => _pet.Wake());
        }
        var snooze = new ToolStripMenuItem(_pet.SnoozedUntil is null ? "Snooze" : "Change snooze");
        foreach (var minutes in new[] { 2, 5, 10, 30, 60 })
            snooze.DropDownItems.Add($"{minutes} minutes", null, (_, _) => _pet.Snooze(TimeSpan.FromMinutes(minutes)));
        _menu.Items.Add(snooze);

        var movement = new ToolStripMenuItem("Movement");
        movement.DropDownItems.Add(Check("Stay where I put it", !_pet.Settings.FollowCursor, () => _pet.SetFollowCursor(false)));
        movement.DropDownItems.Add(Check("Follow the cursor", _pet.Settings.FollowCursor, () => _pet.SetFollowCursor(true)));
        _menu.Items.Add(movement);
        _menu.Items.Add(new ToolStripSeparator());

        _menu.Items.Add(Check("Mute sounds", _pet.Settings.Muted, () => { _pet.Settings.Muted ^= true; _pet.Settings.Save(); }));

        if (Native.CanHideFromCapture)
            _menu.Items.Add(Check("Hide from screenshots and sharing", _pet.Settings.HideFromCapture, () => _pet.SetHideFromCapture(!_pet.Settings.HideFromCapture)));
        _menu.Items.Add(Check("Show when idle", _pet.Settings.ShowWhenIdle, () => _pet.SetShowWhenIdle(!_pet.Settings.ShowWhenIdle)));

        var size = new ToolStripMenuItem("Size");
        foreach (var (name, value) in new[] { ("Small", 2), ("Medium", 3), ("Large", 4) })
            size.DropDownItems.Add(Check(name, _pet.Settings.Size == value, () => _pet.SetSize(value)));
        _menu.Items.Add(size);

        var characters = new ToolStripMenuItem("Character");
        foreach (var id in Character.List())
            characters.DropDownItems.Add(Check(id, id.Equals(_pet.Settings.Character, StringComparison.OrdinalIgnoreCase), () => _pet.SetCharacter(id)));
        characters.DropDownItems.Add(new ToolStripSeparator());
        characters.DropDownItems.Add("Open characters folder", null, (_, _) =>
        {
            Directory.CreateDirectory(Character.UserFolder);
            Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"\"{Character.UserFolder}\"");
        });
        _menu.Items.Add(characters);

        var test = new ToolStripMenuItem("Test a reaction");
        foreach (var (name, evt) in new[] { ("Working", PetEvent.Working), ("Finished", PetEvent.Finished),
                     ("Needs input", PetEvent.NeedsInput), ("Failed", PetEvent.Failed), ("Back to idle", PetEvent.Cancelled) })
            test.DropDownItems.Add(name, null, (_, _) => _pet.Receive(new PetMessage(evt, "test", "menu", "")));
        _menu.Items.Add(test);

        _menu.Items.Add("Reset position", null, (_, _) => _pet.ResetPosition());
        _menu.Items.Add(Check("Start with Windows", StartsWithWindows, () => StartsWithWindows ^= true));
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Quit", null, (_, _) => Application.Current.Shutdown());

        // Submenus are windows of their own, created when they first open.
        foreach (var item in _menu.Items.OfType<ToolStripMenuItem>().Where(i => i.HasDropDownItems))
            item.DropDownOpened += (_, _) => Native.HideFromCapture(item.DropDown.Handle, _pet.Settings.HideFromCapture);
    }

    private static ToolStripMenuItem Check(string text, bool on, Action click) => new(text, null, (_, _) => click()) { Checked = on };

    private static bool StartsWithWindows
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(RunName) is not null;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue(RunName, $"\"{Environment.ProcessPath}\"");
            else key.DeleteValue(RunName, throwOnMissingValue: false);
        }
    }

    private static Icon DrawIcon()
    {
        using var bmp = new Bitmap(16, 16);
        using (var g = Graphics.FromImage(bmp))
        {
            void Fill(string color, int x, int y, int w, int h)
            {
                using var brush = new SolidBrush(ColorTranslator.FromHtml(color));
                g.FillRectangle(brush, x, y, w, h);
            }
            Fill("#4fd8c4", 7, 0, 3, 3); Fill("#8d93ab", 8, 3, 1, 2);
            Fill("#ff7a66", 0, 8, 16, 4);
            Fill("#f4efe6", 1, 5, 14, 11);
            Fill("#2b3358", 3, 7, 10, 7);
            Fill("#8ff5e2", 5, 9, 2, 3); Fill("#8ff5e2", 9, 9, 2, 3);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }
}

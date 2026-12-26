using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using MimeKit;
using QingTie.Models;
using QingTie.Services;

namespace QingTie.Tests;

internal static class Program
{
    private static int _passed;
    private static readonly List<string> Failures = new();

    private static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.WriteLine("QingTie core tests");
        Console.WriteLine("==================");

        RunDetectorTests();
        RunTriggerKeyTests();
        RunDataStoreTests();
        RunSnippetUsageTests();
        RunKeyboardHookCallbackTests();
        RunMouseHookCallbackTests();
        RunPalettePlacementTests();
        RunPaletteItemLabelTests();
        RunPhoneRelayTests();
        RunEmailOtpTests();
        RunOtpHistoryTests();

        Console.WriteLine();
        Console.WriteLine($"Passed: {_passed}, Failed: {Failures.Count}");
        foreach (var failure in Failures)
        {
            Console.WriteLine("  FAIL: " + failure);
        }

        return Failures.Count == 0 ? 0 : 1;
    }

    private static void Check(string name, bool condition)
    {
        if (condition)
        {
            _passed++;
        }
        else
        {
            Failures.Add(name);
        }
    }

    private static void RunDetectorTests()
    {
        const int space = 0x20;
        const int aKey = 0x41;

        // The common case: tap, release, tap quickly.
        var detector = new DoubleTapDetector(space, 360);
        Check("first press passes through", detector.OnKeyDown(space, false, 1000) == TapDecision.Pass);
        Check("first release passes through", detector.OnKeyUp(space, false, 1040) == TapDecision.Pass);
        Check("second press triggers", detector.OnKeyDown(space, false, 1120) == TapDecision.Trigger);
        Check("second release is swallowed", detector.OnKeyUp(space, false, 1150) == TapDecision.Swallow);

        // A new pair works right after the previous trigger.
        Check("new pair first press passes", detector.OnKeyDown(space, false, 1300) == TapDecision.Pass);
        Check("new pair first release passes", detector.OnKeyUp(space, false, 1320) == TapDecision.Pass);
        Check("new pair second press triggers", detector.OnKeyDown(space, false, 1400) == TapDecision.Trigger);
        Check("new pair second release swallowed", detector.OnKeyUp(space, false, 1420) == TapDecision.Swallow);

        // Exact threshold boundary triggers; one millisecond beyond starts over.
        detector = new DoubleTapDetector(space, 360);
        detector.OnKeyDown(space, false, 100);
        detector.OnKeyUp(space, false, 120);
        Check("second press at threshold triggers", detector.OnKeyDown(space, false, 460) == TapDecision.Trigger);
        detector.OnKeyUp(space, false, 470);
        detector.OnKeyDown(space, false, 500);
        detector.OnKeyUp(space, false, 520);
        Check("second press past threshold does not trigger",
            detector.OnKeyDown(space, false, 861) == TapDecision.Pass);
        detector.OnKeyUp(space, false, 880);
        Check("press after an expired slow pair starts a fresh pair and the next tap triggers",
            detector.OnKeyDown(space, false, 1000) == TapDecision.Trigger);

        // A held key with auto-repeat must never count as a tap.
        detector = new DoubleTapDetector(space, 360);
        Check("held key first down passes", detector.OnKeyDown(space, false, 0) == TapDecision.Pass);
        Check("held key repeat passes", detector.OnKeyDown(space, false, 30) == TapDecision.Pass);
        Check("held key repeat still passes", detector.OnKeyDown(space, false, 60) == TapDecision.Pass);
        Check("held key release passes", detector.OnKeyUp(space, false, 90) == TapDecision.Pass);
        Check("press after a held release does not trigger",
            detector.OnKeyDown(space, false, 120) == TapDecision.Pass);

        // Another key between the two taps cancels the pending first tap.
        detector = new DoubleTapDetector(space, 360);
        detector.OnKeyDown(space, false, 0);
        detector.OnKeyUp(space, false, 20);
        detector.OnKeyDown(aKey, false, 40);
        detector.OnKeyUp(aKey, false, 50);
        Check("typing between taps cancels trigger", detector.OnKeyDown(space, false, 70) == TapDecision.Pass);
        detector.OnKeyUp(space, false, 90);
        Check("first tap after interruption can begin a new pair",
            detector.OnKeyDown(space, false, 110) == TapDecision.Trigger);

        // Another key pressed while the first trigger key is still down invalidates it.
        detector = new DoubleTapDetector(space, 360);
        detector.OnKeyDown(space, false, 0);
        detector.OnKeyDown(aKey, false, 20);
        detector.OnKeyUp(aKey, false, 30);
        detector.OnKeyUp(space, false, 40);
        Check("interleaved key while held cancels trigger",
            detector.OnKeyDown(space, false, 60) == TapDecision.Pass);

        // Injected events never drive the detector.
        detector = new DoubleTapDetector(space, 360);
        Check("injected down passes", detector.OnKeyDown(space, true, 0) == TapDecision.Pass);
        Check("injected up passes", detector.OnKeyUp(space, true, 20) == TapDecision.Pass);
        Check("injected down never triggers", detector.OnKeyDown(space, true, 40) == TapDecision.Pass);

        // Configurable trigger keys.
        detector = new DoubleTapDetector(0xA3, 360);
        Check("right ctrl first press passes", detector.OnKeyDown(0xA3, false, 0) == TapDecision.Pass);
        Check("right ctrl release passes", detector.OnKeyUp(0xA3, false, 25) == TapDecision.Pass);
        Check("right ctrl second press triggers", detector.OnKeyDown(0xA3, false, 80) == TapDecision.Trigger);
        Check("space does not trigger right ctrl mode",
            detector.OnKeyDown(space, false, 100) == TapDecision.Pass);

        // Reset clears a pending first tap.
        detector = new DoubleTapDetector(space, 360);
        detector.OnKeyDown(space, false, 0);
        detector.OnKeyUp(space, false, 20);
        detector.Reset();
        Check("reset clears pending first tap", detector.OnKeyDown(space, false, 50) == TapDecision.Pass);
    }

    private static void RunTriggerKeyTests()
    {
        Check("Space maps to VK_SPACE", TriggerKeys.ToVirtualKey(TriggerKeys.Space) == 0x20);
        Check("RightCtrl maps to VK_RCONTROL", TriggerKeys.ToVirtualKey(TriggerKeys.RightCtrl) == 0xA3);
        Check("RightAlt maps to VK_RMENU", TriggerKeys.ToVirtualKey(TriggerKeys.RightAlt) == 0xA5);
        Check("unknown trigger falls back to Space", TriggerKeys.Get("bogus").Key == TriggerKeys.Space);
        Check("default popup position is below the mouse",
            new AppSettings().PopupPosition == PopupPositions.MouseBelow);
        Check("center popup position is preserved", PopupPositions.Normalize("Center") == PopupPositions.Center);
        Check("legacy bottom-right setting migrates to mouse-below",
            PopupPositions.Normalize("BottomRight") == PopupPositions.MouseBelow);
        Check("unknown popup position falls back to mouse-below",
            PopupPositions.Normalize("Bogus") == PopupPositions.MouseBelow);
        var defaults = new AppSettings();
        Check("keyboard trigger is enabled by default", defaults.KeyboardEnabled);
        Check("mouse trigger is disabled by default", !defaults.MouseEnabled);
        Check("default mouse trigger type is middle", defaults.MouseTrigger == MouseTriggers.Middle);
        Check("delete confirmation is enabled by default", defaults.ConfirmBeforeDelete);
        Check("phone relay is disabled by default", !defaults.PhoneRelayEnabled);
        Check("phone relay uses the default port", defaults.PhoneRelayPort == PhoneRelayProtocol.DefaultPort);
        Check("email OTP relay is disabled by default", !defaults.EmailOtpEnabled);
        Check("email OTP address is empty by default", defaults.EmailOtpAddress.Length == 0);
        Check("visual guide is unseen by default", !defaults.GuideSeen);
        Check("middle mouse trigger type is preserved", MouseTriggers.Normalize("Middle") == MouseTriggers.Middle);
        Check("side mouse trigger type is preserved", MouseTriggers.Normalize("Side") == MouseTriggers.Side);
        Check("unknown mouse trigger type falls back to middle",
            MouseTriggers.Normalize("Bogus") == MouseTriggers.Middle);
        Check("legacy off type becomes middle when re-enabled",
            MouseTriggers.Normalize(MouseTriggers.LegacyOff) == MouseTriggers.Middle);
    }

    private static void RunDataStoreTests()
    {
        var root = Path.Combine(Path.GetTempPath(), "QingTieTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var store = new AppDataStore(root);
            Check("fresh store has no load error", !store.HadLoadError);
            Check("fresh store has default settings", store.Data.Settings.TriggerKey == TriggerKeys.Space);
            Check("fresh store defaults to mouse-below popup",
                store.Data.Settings.PopupPosition == PopupPositions.MouseBelow);
            Check("fresh store enables keyboard trigger by default", store.Data.Settings.KeyboardEnabled);
            Check("fresh store disables mouse trigger by default", !store.Data.Settings.MouseEnabled);
            Check("fresh store uses middle mouse trigger type",
                store.Data.Settings.MouseTrigger == MouseTriggers.Middle);
            Check("fresh store confirms before deleting by default", store.Data.Settings.ConfirmBeforeDelete);
            Check("fresh store has no snippets", store.Data.Snippets.Count == 0);

            store.Data.Settings.DoubleTapWindowMs = 400;
            store.Data.Settings.PopupPosition = PopupPositions.Center;
            store.Data.Settings.KeyboardEnabled = false;
            store.Data.Settings.MouseEnabled = true;
            store.Data.Settings.MouseTrigger = MouseTriggers.Side;
            store.Data.Settings.ConfirmBeforeDelete = false;
            var relayKey = PhoneRelayProtocol.CreateKeyHex();
            store.Data.Settings.PhoneRelayEnabled = true;
            store.Data.Settings.PhoneRelayKey = relayKey;
            store.Data.Settings.PhoneRelayPort = 48222;
            store.Data.Settings.EmailOtpEnabled = true;
            store.Data.Settings.EmailOtpAddress = "tester@qq.com";
            store.Data.Settings.EmailOtpProtectedSecret = EmailSecretProtector.Protect("test-auth-code");
            store.Data.Settings.GuideSeen = true;
            store.Data.Snippets.Add(new Snippet
            {
                Title = "QQ 号",
                Content = "1234567890",
                AccentHex = "#F26A4B"
            });
            store.Data.Snippets.Add(new Snippet
            {
                Title = "多行地址",
                Content = "第一行\n第二行",
                AccentHex = "#3C82C7"
            });
            store.Save();

            var reloaded = new AppDataStore(root);
            Check("save and reload settings", reloaded.Data.Settings.DoubleTapWindowMs == 400);
            Check("save and reload popup position", reloaded.Data.Settings.PopupPosition == PopupPositions.Center);
            Check("save and reload keyboard switch", !reloaded.Data.Settings.KeyboardEnabled);
            Check("save and reload mouse switch", reloaded.Data.Settings.MouseEnabled);
            Check("save and reload mouse trigger type", reloaded.Data.Settings.MouseTrigger == MouseTriggers.Side);
            Check("save and reload delete confirmation preference", !reloaded.Data.Settings.ConfirmBeforeDelete);
            Check("save and reload phone relay switch", reloaded.Data.Settings.PhoneRelayEnabled);
            Check("save and reload phone relay key", reloaded.Data.Settings.PhoneRelayKey == relayKey);
            Check("save and reload phone relay port", reloaded.Data.Settings.PhoneRelayPort == 48222);
            Check("save and reload email OTP switch", reloaded.Data.Settings.EmailOtpEnabled);
            Check("save and reload email OTP address", reloaded.Data.Settings.EmailOtpAddress == "tester@qq.com");
            Check("save and reload protected email secret",
                EmailSecretProtector.Unprotect(reloaded.Data.Settings.EmailOtpProtectedSecret) == "test-auth-code");
            Check("save and reload visual guide seen flag", reloaded.Data.Settings.GuideSeen);
            Check("new settings no longer write the legacy master switch",
                !File.ReadAllText(store.FilePath).Contains("\"IsEnabled\""));
            Check("save and reload snippets", reloaded.Data.Snippets.Count == 2);
            Check("snippet order is preserved across saves", reloaded.Data.Snippets[0].Title == "QQ 号");
            Check("Chinese content round-trips", reloaded.Data.Snippets[0].Title == "QQ 号");
            Check("multiline content preserved", reloaded.Data.Snippets[1].Content == "第一行\n第二行");
            Check("preview flattens newlines", reloaded.Data.Snippets[1].PreviewText == "第一行 第二行");
            Check("temp save file is cleaned up", !File.Exists(store.FilePath + ".tmp"));

            File.WriteAllText(store.FilePath, "{ this is not valid json");
            var corrupt = new AppDataStore(root);
            Check("corrupt data sets the error flag", corrupt.HadLoadError);
            Check("corrupt data is backed up", corrupt.BackupPath is not null && File.Exists(corrupt.BackupPath));
            Check("corrupt data resets cleanly", corrupt.Data.Snippets.Count == 0);

            var odd = new AppData
            {
                Settings = new AppSettings
                {
                    KeyboardEnabled = false,
                    MouseEnabled = true,
                    TriggerKey = "Bogus",
                    PopupPosition = "BottomRight",
                    MouseTrigger = "Bogus",
                    DoubleTapWindowMs = 9999
                },
                Snippets = new List<Snippet>
                {
                    new() { Title = "   ", Content = "ignored" },
                    new() { Title = "有效", Content = "保留", AccentHex = "" }
                }
            };
            File.WriteAllText(store.FilePath, JsonSerializer.Serialize(odd));
            var normalized = new AppDataStore(root);
            Check("unknown trigger normalized", normalized.Data.Settings.TriggerKey == TriggerKeys.Space);
            Check("legacy popup position normalized to mouse-below",
                normalized.Data.Settings.PopupPosition == PopupPositions.MouseBelow);
            Check("unknown mouse trigger normalized",
                normalized.Data.Settings.MouseTrigger == MouseTriggers.Middle);
            Check("independent switches survive normalization",
                !normalized.Data.Settings.KeyboardEnabled && normalized.Data.Settings.MouseEnabled);
            Check("threshold clamped high", normalized.Data.Settings.DoubleTapWindowMs == 600);
            Check("empty snippet titles dropped", normalized.Data.Snippets.Count == 1);
            Check("empty accent gets fallback", normalized.Data.Snippets[0].AccentHex == "#F26A4B");
            Check("reloaded data has no error flag", !normalized.HadLoadError);

            // v1.1.2 and earlier used one master IsEnabled flag and Off/Middle/Side.
            var legacyCases = new[]
            {
                (Json: """{"Version":1,"Settings":{"IsEnabled":true,"TriggerKey":"Space","MouseTrigger":"Middle","DoubleTapWindowMs":360},"Snippets":[]}""", Keyboard: true, Mouse: true, Type: MouseTriggers.Middle),
                (Json: """{"Version":1,"Settings":{"IsEnabled":false,"TriggerKey":"Space","MouseTrigger":"Side","DoubleTapWindowMs":360},"Snippets":[]}""", Keyboard: false, Mouse: false, Type: MouseTriggers.Side),
                (Json: """{"Version":1,"Settings":{"IsEnabled":true,"TriggerKey":"Space","MouseTrigger":"Off","DoubleTapWindowMs":360},"Snippets":[]}""", Keyboard: true, Mouse: false, Type: MouseTriggers.Middle),
                (Json: """{"Version":1,"Settings":{"IsEnabled":true,"TriggerKey":"Space","DoubleTapWindowMs":360},"Snippets":[]}""", Keyboard: true, Mouse: false, Type: MouseTriggers.Middle)
            };
            foreach (var legacyCase in legacyCases)
            {
                File.WriteAllText(store.FilePath, legacyCase.Json);
                var migrated = new AppDataStore(root);
                Check("legacy master switch migrates to keyboard switch",
                    migrated.Data.Settings.KeyboardEnabled == legacyCase.Keyboard);
                Check("legacy mouse type migrates to mouse switch",
                    migrated.Data.Settings.MouseEnabled == legacyCase.Mouse);
                Check("legacy mouse type is normalized during migration",
                    migrated.Data.Settings.MouseTrigger == legacyCase.Type);
                Check("legacy files keep delete confirmation enabled by default",
                    migrated.Data.Settings.ConfirmBeforeDelete);
                Check("legacy master flag is cleared after migration",
                    migrated.Data.Settings.IsEnabled is null);
            }

            File.WriteAllText(store.FilePath, legacyCases[0].Json);
            var migrateAndSave = new AppDataStore(root);
            migrateAndSave.Save();
            var migratedReload = new AppDataStore(root);
            Check("migrated switches persist after saving",
                migratedReload.Data.Settings.KeyboardEnabled &&
                migratedReload.Data.Settings.MouseEnabled &&
                migratedReload.Data.Settings.MouseTrigger == MouseTriggers.Middle);
            Check("saved migrated data drops the legacy master switch",
                !File.ReadAllText(store.FilePath).Contains("\"IsEnabled\""));
        }
        finally
        {
            try
            {
                Directory.Delete(root, recursive: true);
            }
            catch
            {
            }
        }
    }

    private static void RunSnippetUsageTests()
    {
        var a = new Snippet { Id = "a", Title = "身份证", Content = "first" };
        var b = new Snippet { Id = "b", Title = "手机号", Content = "second" };
        var c = new Snippet { Id = "c", Title = "邮箱", Content = "third" };
        var d = new Snippet { Id = "d", Title = "QQ 号", Content = "fourth" };
        var snippets = new List<Snippet> { a, b, c, d };
        var firstUsedAt = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

        var used = SnippetUsage.MarkUsed(snippets, d, firstUsedAt);
        Check("selecting the fourth snippet moves it to first",
            ReferenceEquals(snippets[0], d) &&
            ReferenceEquals(snippets[1], a) &&
            ReferenceEquals(snippets[2], b) &&
            ReferenceEquals(snippets[3], c));
        Check("usage update keeps the list object", ReferenceEquals(used, d));
        Check("usage count increments", d.UseCount == 1);
        Check("last used time is recorded", d.LastUsedAtUtc == firstUsedAt);

        SnippetUsage.MarkUsed(snippets, b, firstUsedAt.AddSeconds(1));
        Check("the next selected snippet becomes first",
            snippets.Select(snippet => snippet.Id).SequenceEqual(new[] { "b", "d", "a", "c" }));

        SnippetUsage.MarkUsed(snippets, b, firstUsedAt.AddSeconds(2));
        Check("selecting the first snippet again keeps the order stable",
            snippets.Select(snippet => snippet.Id).SequenceEqual(new[] { "b", "d", "a", "c" }));
        Check("repeated use increments the count", b.UseCount == 2);

        var staleCopy = d.Clone();
        staleCopy.UseCount = 99;
        var resolved = SnippetUsage.MarkUsed(snippets, staleCopy, firstUsedAt.AddSeconds(3));
        Check("a stale object reference resolves to the list instance by id",
            ReferenceEquals(resolved, d) &&
            ReferenceEquals(snippets[0], d) &&
            snippets.Count == 4);
        Check("stale usage does not duplicate or inflate the counter",
            d.UseCount == 2 && staleCopy.UseCount == 99);
    }

    private static void RunKeyboardHookCallbackTests()
    {
        var hook = new KeyboardHook(0x20, 360)
        {
            SuppressWhenOwnProcessForeground = false
        };
        hook.SetEnabled(true);
        var triggers = 0;
        hook.DoubleTapped += () => triggers++;
        var callback = typeof(KeyboardHook).GetMethod(
            "HookCallback",
            BindingFlags.Instance | BindingFlags.NonPublic)!;

        var blockSize = Marshal.SizeOf<NativeMethods.KBDLLHOOKSTRUCT>();
        long Inject(uint virtualKey, uint flags, bool keyUp, uint hookFlags = 0)
        {
            var block = Marshal.AllocHGlobal(blockSize);
            try
            {
                var data = new NativeMethods.KBDLLHOOKSTRUCT
                {
                    vkCode = virtualKey,
                    scanCode = 0,
                    flags = hookFlags,
                    time = 0,
                    dwExtraInfo = UIntPtr.Zero
                };
                Marshal.StructureToPtr(data, block, false);
                var message = keyUp
                    ? (flags == 0x0104 ? NativeMethods.WM_SYSKEYUP : NativeMethods.WM_KEYUP)
                    : (flags == 0x0104 ? NativeMethods.WM_SYSKEYDOWN : NativeMethods.WM_KEYDOWN);
                var result = (IntPtr)callback.Invoke(
                    hook,
                    new object[] { 0, new IntPtr(message), block })!;
                return result.ToInt64();
            }
            finally
            {
                Marshal.FreeHGlobal(block);
            }
        }

        Check("hook callback passes first space down", Inject(0x20, 0, false) == 0);
        Check("hook callback passes first space up", Inject(0x20, 0, true) == 0);
        Check("hook callback swallows triggering space down", Inject(0x20, 0, false) == 1);
        Check("hook callback raises one trigger", triggers == 1);
        Check("hook callback swallows triggering space up", Inject(0x20, 0, true) == 1);

        var beforeInjected = triggers;
        Check("hook callback ignores injected down", Inject(0x20, 0, false, 0x10) == 0);
        Check("hook callback ignores injected up", Inject(0x20, 0, true, 0x10) == 0);
        Check("injected input never triggers the hook", triggers == beforeInjected);

        var rightAltHook = new KeyboardHook(0xA5, 360)
        {
            SuppressWhenOwnProcessForeground = false
        };
        rightAltHook.SetEnabled(true);
        var altTriggers = 0;
        rightAltHook.DoubleTapped += () => altTriggers++;
        var altCallback = typeof(KeyboardHook).GetMethod(
            "HookCallback",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        long AltInject(bool keyUp)
        {
            var block = Marshal.AllocHGlobal(blockSize);
            try
            {
                var data = new NativeMethods.KBDLLHOOKSTRUCT { vkCode = 0xA5 };
                Marshal.StructureToPtr(data, block, false);
                var message = keyUp ? NativeMethods.WM_SYSKEYUP : NativeMethods.WM_SYSKEYDOWN;
                return ((IntPtr)altCallback.Invoke(
                    rightAltHook,
                    new object[] { 0, new IntPtr(message), block })!).ToInt64();
            }
            finally
            {
                Marshal.FreeHGlobal(block);
            }
        }

        Check("right-alt syskey down passes first time", AltInject(false) == 0);
        Check("right-alt syskey up passes", AltInject(true) == 0);
        Check("right-alt second syskey down triggers", AltInject(false) == 1);
        Check("right-alt syskey up swallowed after trigger", AltInject(true) == 1);
        Check("right-alt hook raises one trigger", altTriggers == 1);
    }

    private static void RunPalettePlacementTests()
    {
        var work = new NativeMethods.RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1040 };

        var below = PalettePlacement.CalculateBelowMouse(444, 400, work, 500, 400);
        Check("palette opens below the mouse by default", below == (494, 418));

        var nearRight = PalettePlacement.CalculateBelowMouse(444, 400, work, 1900, 400);
        Check("palette shifts left below the mouse at the right screen edge", nearRight == (1468, 418));

        var nearBottom = PalettePlacement.CalculateBelowMouse(444, 400, work, 1000, 1000);
        Check("palette flips above the mouse when the bottom is full", nearBottom == (994, 588));

        var smallWork = new NativeMethods.RECT { Left = 0, Top = 0, Right = 700, Bottom = 500 };
        var rightSide = PalettePlacement.CalculateBelowMouse(300, 350, smallWork, 50, 200);
        Check("palette moves beside the mouse when neither below nor above fits",
            rightSide == (68, 142));

        var leftSide = PalettePlacement.CalculateBelowMouse(300, 350, smallWork, 650, 200);
        Check("palette uses the left side when the right side has no room",
            leftSide == (332, 142));

        var noRoom = PalettePlacement.CalculateBelowMouse(444, 400, smallWork, 350, 250);
        Check("palette stays on screen when every side is too small", noRoom == (248, 92));

        var center = PalettePlacement.Calculate(PopupPositions.Center, 444, 400, work, 500, 400);
        Check("center option centers the palette on the primary work area", center == (738, 320));

        var secondMonitor = new NativeMethods.RECT { Left = 1920, Top = 40, Right = 3840, Bottom = 1080 };
        var secondCenter = PalettePlacement.Calculate(PopupPositions.Center, 444, 400, secondMonitor, 0, 0);
        Check("center option centers on the active window's secondary monitor",
            secondCenter == (2658, 360));

        var mouseBelow = PalettePlacement.Calculate(
            PopupPositions.MouseBelow, 444, 400, work, 500, 400);
        Check("mouse-below option is selected explicitly", mouseBelow == (494, 418));

        var fallback = PalettePlacement.Calculate("Bogus", 444, 400, work, 500, 400);
        Check("unknown placement option falls back to mouse-below", fallback == (494, 418));
    }

    private static void RunPaletteItemLabelTests()
    {
        var snippet = new Snippet { Title = "示例", Content = "内容" };
        Check("palette label shows single digit 9", new PaletteItem(snippet, 9).IndexLabel == "9");
        Check("palette label shows 10", new PaletteItem(snippet, 10).IndexLabel == "10");
        Check("palette label shows 11", new PaletteItem(snippet, 11).IndexLabel == "11");
        Check("palette label shows a three-digit index", new PaletteItem(snippet, 123).IndexLabel == "123");
    }

    private static void RunPhoneRelayTests()
    {
        var key = PhoneRelayProtocol.CreateKeyHex();
        Check("relay key has 256 bits", key.Length == 64 && PhoneRelayProtocol.IsValidKey(key));
        Check("relay key is random", key != PhoneRelayProtocol.CreateKeyHex());
        Check("invalid relay key is rejected",
            !PhoneRelayProtocol.IsValidKey("abc") && !PhoneRelayProtocol.IsValidKey(new string('z', 64)));

        var pairing = PhoneRelayProtocol.BuildPairingJson(
            new[] { "192.168.1.8", "192.168.1.8", "10.0.0.2" }, 48123, key);
        using (var pairingDoc = JsonDocument.Parse(pairing))
        {
            var root = pairingDoc.RootElement;
            Check("pairing payload has app marker",
                root.GetProperty("app").GetString() == PhoneRelayProtocol.AppMarker);
            Check("pairing payload carries port", root.GetProperty("port").GetInt32() == 48123);
            Check("pairing payload deduplicates hosts", root.GetProperty("hosts").GetArrayLength() == 2);
            Check("pairing payload carries key", root.GetProperty("key").GetString() == key);
        }

        var plaintext = PhoneRelayProtocol.BuildOtpJson("123456", "10691234", "Pixel 8");
        var envelope = PhoneRelayProtocol.CreateEnvelope(key, plaintext);
        Check("encrypted envelope hides the code", !envelope.Contains("123456"));
        Check("envelope round-trips with the same key",
            PhoneRelayProtocol.TryOpenEnvelope(key, envelope, out var opened, out _) && opened == plaintext);
        Check("envelope rejects a different key",
            !PhoneRelayProtocol.TryOpenEnvelope(PhoneRelayProtocol.CreateKeyHex(), envelope, out _, out _));
        var dataStart = envelope.IndexOf("\"data\":\"", StringComparison.Ordinal) + 8;
        var tampered = envelope[..dataStart] + (envelope[dataStart] == 'A' ? 'B' : 'A') + envelope[(dataStart + 1)..];
        Check("envelope rejects tampering",
            !PhoneRelayProtocol.TryOpenEnvelope(key, tampered, out _, out _));
        Check("OTP message parses code and source",
            PhoneRelayProtocol.TryParseOtp(plaintext, out var parsed, out _) &&
            parsed.Code == "123456" && parsed.Sender == "10691234");
        Check("OTP message defaults to five minutes when ttl is absent", parsed.ValidForSeconds == 300);
        Check("OTP message reads sender and validity from the phone",
            PhoneRelayProtocol.TryParseOtp(
                "{\"code\":\"123456\",\"sender\":\"转转\",\"ttl\":360}",
                out var timed,
                out _) &&
            timed.Sender == "转转" && timed.ValidForSeconds == 360);
        Check("OTP message tolerates a missing or invalid ttl",
            PhoneRelayProtocol.TryParseOtp(
                "{\"code\":\"123456\",\"sender\":\"转转\",\"ttl\":\"bad\"}",
                out var untimed,
                out _) &&
            untimed.ValidForSeconds == 300);
        Check("OTP message rejects a short code",
            !PhoneRelayProtocol.TryParseOtp("{\"code\":\"12a4\"}", out _, out _));
        Check("OTP message rejects a non-numeric code",
            !PhoneRelayProtocol.TryParseOtp("{\"code\":\"12ab56\"}", out _, out _));
        Check("OTP message rejects an overlong code",
            !PhoneRelayProtocol.TryParseOtp("{\"code\":\"123456789\"}", out _, out _));

        var lanHosts = PhoneRelayNetwork.GetLocalIPv4Addresses();
        Check("LAN address candidates are non-loopback IPv4",
            lanHosts.All(value => IPAddress.TryParse(value, out var address) &&
                                  address.AddressFamily == AddressFamily.InterNetwork &&
                                  !IPAddress.IsLoopback(address)));

        var port = FindFreePort();
        using var service = new PhoneRelayService();
        var received = new TaskCompletionSource<PhoneOtp>(TaskCreationOptions.RunContinuationsAsynchronously);
        service.OtpReceived += otp => received.TrySetResult(otp);
        Check("relay service starts on a free port", service.Start(port, key));
        using var client = new TcpClient();
        client.Connect(IPAddress.Loopback, port);
        var stream = client.GetStream();
        var request = Encoding.UTF8.GetBytes(
            PhoneRelayProtocol.CreateEnvelope(key, PhoneRelayProtocol.BuildOtpJson("654321", "1069", "Test")) + "\n");
        stream.Write(request, 0, request.Length);
        stream.Flush();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var response = reader.ReadLine();
        Check("relay service acks an encrypted OTP",
            response is not null &&
            PhoneRelayProtocol.TryOpenEnvelope(key, response, out var ack, out _) &&
            ack.Contains("\"ok\":true", StringComparison.Ordinal));
        Check("relay service raises the decrypted OTP",
            received.Task.Wait(3000) && received.Task.Result.Code == "654321" &&
            received.Task.Result.Sender == "1069");
        service.Stop();
        Check("relay service stops", !service.IsRunning);
    }

    private static int FindFreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    private static void RunOtpHistoryTests()
    {
        var directory = Path.Combine(Path.GetTempPath(), "QingTieHistoryTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var store = new OtpHistoryStore(directory);
            Check("OTP history starts empty", store.Entries.Count == 0);
            var first = new OtpHistoryEntry
            {
                ReceivedAt = DateTimeOffset.Now.AddMinutes(-2),
                Channel = "phone",
                Sender = "转转",
                Code = "3703",
                ValidForSeconds = 360
            };
            var second = new OtpHistoryEntry
            {
                ReceivedAt = DateTimeOffset.Now,
                Channel = "email",
                Sender = "Epic Games",
                Code = "482913",
                ValidForSeconds = 600
            };
            store.Add(first);
            store.Add(second);
            Check("OTP history keeps newest first",
                store.Entries.Count == 2 && store.Entries[0].Code == "482913" &&
                store.Entries[1].Code == "3703");
            Check("OTP history renders channel, sender and validity",
                store.Entries[0].ChannelLabel == "邮箱" &&
                store.Entries[0].SenderText == "Epic Games" &&
                store.Entries[0].ValidityText == "有效 10 分钟" &&
                store.Entries[1].ChannelLabel == "手机" &&
                store.Entries[1].SenderText == "转转" &&
                store.Entries[1].ValidityText == "有效 6 分钟");
            Check("OTP history is written to a local file", File.Exists(store.FilePath));
            var reloaded = new OtpHistoryStore(directory);
            Check("OTP history survives a restart",
                reloaded.Entries.Count == 2 && reloaded.Entries[0].Code == "482913");

            for (var i = 0; i < OtpHistoryStore.MaxEntries + 7; i++)
            {
                reloaded.Add(new OtpHistoryEntry
                {
                    ReceivedAt = DateTimeOffset.Now,
                    Channel = "phone",
                    Sender = "测试",
                    Code = (100000 + i).ToString(),
                    ValidForSeconds = 300
                });
            }
            Check("OTP history is capped at 200 records", reloaded.Entries.Count == OtpHistoryStore.MaxEntries);
            reloaded.Clear();
            Check("OTP history can be cleared", reloaded.Entries.Count == 0);
            Check("cleared OTP history remains cleared after restart",
                new OtpHistoryStore(directory).Entries.Count == 0);

            AppLog.Initialize(directory);
            AppLog.Info("日志测试 · 信息");
            AppLog.Warn("日志测试 · 警告");
            var logText = AppLog.ReadText();
            Check("runtime log records timestamped info and warnings",
                logText.Contains("[信息] 日志测试 · 信息", StringComparison.Ordinal) &&
                logText.Contains("[警告] 日志测试 · 警告", StringComparison.Ordinal));
            Check("runtime log is written to a local file", File.Exists(AppLog.FilePath));
            AppLog.Clear();
            Check("runtime log can be cleared", AppLog.ReadText().Length == 0);
        }
        finally
        {
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch
            {
            }
        }
    }

    private static void RunEmailOtpTests()
    {
        var hit = EmailOtpParser.Extract("Epic Games 安全码", "您的安全码为：482913，10 分钟内有效，请勿泄露。");
        Check("email parser extracts Chinese security code", hit?.Code == "482913");
        Check("email parser keeps subject as source", hit?.Sender == "Epic Games 安全码");
        Check("email parser reads ten-minute validity", hit?.ValidForSeconds == 600);
        Check("email parser extracts English verification code",
            EmailOtpParser.Extract("Your login code", "Your verification code is 736251. Do not share it.")?.Code == "736251");
        Check("email parser handles full-width digits",
            EmailOtpParser.Extract("登录确认", "验证码：１２３４５６")?.Code == "123456");
        Check("email parser handles text before code",
            EmailOtpParser.Extract("登录确认", "123456 是您的验证码，请勿泄露")?.Code == "123456");
        Check("email parser ignores unrelated mail",
            EmailOtpParser.Extract("订单通知", "订单 123456 已发货，请注意查收。") is null);
        Check("email parser ignores phone number as code",
            EmailOtpParser.Extract("短信通知", "验证码已发送至手机 13800001234。") is null);

        var htmlMessage = new MimeMessage();
        htmlMessage.From.Add(new MailboxAddress("Epic Games", "noreply@example.com"));
        htmlMessage.To.Add(new MailboxAddress("Tester", "tester@qq.com"));
        htmlMessage.Subject = "您的 Epic Games 安全码";
        htmlMessage.Body = new TextPart("html")
        {
            Text = "<html><body><style>.x{color:red}</style><p>您的安全码为 <strong>482913</strong></p><p>10 分钟内有效</p></body></html>"
        };
        var htmlHit = EmailOtpParser.Extract(htmlMessage);
        Check("email parser reads HTML mail body", htmlHit?.Code == "482913");
        Check("email parser uses the sender display name as source", htmlHit?.Sender == "Epic Games");
        Check("email parser reads HTML mail validity", htmlHit?.ValidForSeconds == 600);
        Check("email parser defaults to five minutes when validity is absent",
            EmailOtpParser.Extract("您的验证码", "您的验证码为：482913，请勿泄露。")?.ValidForSeconds == 300);

        Check("validity parser reads minutes after a Chinese comma",
            OtpValidityParser.ExtractSeconds("【转转】您的短信验证码为：3703，6分钟内有效。") == 360);
        Check("validity parser reads 有效期 phrases", OtpValidityParser.ExtractSeconds("验证码有效期：10分钟") == 600);
        Check("validity parser reads 请在 phrases", OtpValidityParser.ExtractSeconds("请在2分钟内使用验证码") == 120);
        Check("validity parser reads seconds", OtpValidityParser.ExtractSeconds("验证码 123456，30秒内有效") == 30);
        Check("validity parser reads English minutes",
            OtpValidityParser.ExtractSeconds("This code is valid for 10 minutes.") == 600);
        Check("validity parser handles full-width digits", OtpValidityParser.ExtractSeconds("有效期：６分钟") == 360);
        Check("validity parser ignores out-of-range values",
            OtpValidityParser.ExtractSeconds("有效期 999 分钟") == 0 &&
            OtpValidityParser.ExtractSeconds("验证码 123456，请勿泄露。") == 0);
        Check("validity parser fallback is five minutes", OtpValidityParser.ExtractSecondsOrDefault("验证码 123456") == 300);

        Check("QQ mail address is accepted", EmailOtpService.IsSupportedAddress("123456@qq.com"));
        Check("Foxmail address is accepted", EmailOtpService.IsSupportedAddress("someone@foxmail.com"));
        Check("non-QQ email address is rejected", !EmailOtpService.IsSupportedAddress("someone@gmail.com"));
        Check("malformed email address is rejected", !EmailOtpService.IsSupportedAddress("not-an-email"));

        const string secret = "abcdEFGH12345678";
        var protectedSecret = EmailSecretProtector.Protect(secret);
        Check("email auth code is encrypted at rest",
            protectedSecret.Length > 20 && !protectedSecret.Contains(secret, StringComparison.Ordinal));
        Check("email auth code unprotects for the same user",
            EmailSecretProtector.Unprotect(protectedSecret) == secret);
        var tamperedBytes = Convert.FromBase64String(protectedSecret);
        tamperedBytes[0] ^= 0x01;
        Check("tampered email auth code is rejected safely",
            EmailSecretProtector.Unprotect(Convert.ToBase64String(tamperedBytes)).Length == 0);
    }

    private static void RunMouseHookCallbackTests()
    {
        var callback = typeof(MouseTriggerHook).GetMethod(
            "HookCallback",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var blockSize = Marshal.SizeOf<NativeMethods.MSLLHOOKSTRUCT>();

        long Inject(
            MouseTriggerHook target,
            int message,
            uint mouseData = 0,
            uint flags = 0,
            int x = 500,
            int y = 400)
        {
            var block = Marshal.AllocHGlobal(blockSize);
            try
            {
                var data = new NativeMethods.MSLLHOOKSTRUCT
                {
                    pt = new NativeMethods.POINT { X = x, Y = y },
                    mouseData = mouseData,
                    flags = flags
                };
                Marshal.StructureToPtr(data, block, false);
                return ((IntPtr)callback.Invoke(
                    target,
                    new object[] { 0, new IntPtr(message), block })!).ToInt64();
            }
            finally
            {
                Marshal.FreeHGlobal(block);
            }
        }

        static uint XButtonData(int number) => (uint)number << 16;

        var offHook = new MouseTriggerHook
        {
            SuppressWhenOwnProcessForeground = false,
            UseTimers = false
        };
        offHook.SetEnabled(false);
        Check("disabled mouse hook passes middle down",
            Inject(offHook, NativeMethods.WM_MBUTTONDOWN) == 0);
        Check("disabled mouse hook passes middle up",
            Inject(offHook, NativeMethods.WM_MBUTTONUP) == 0);
        offHook.Dispose();

        var replays = new List<(int Button, NativeMethods.POINT Point)>();
        var triggers = 0;
        var hook = new MouseTriggerHook
        {
            SuppressWhenOwnProcessForeground = false,
            UseTimers = false,
            ReplayOverride = (button, point) => replays.Add((button, point))
        };
        hook.Configure(MouseTriggers.Middle, 360);
        hook.SetEnabled(true);
        hook.DoubleTapped += () => triggers++;

        Check("single middle click down is held", Inject(hook, NativeMethods.WM_MBUTTONDOWN) == 1);
        Check("single middle click up is held", Inject(hook, NativeMethods.WM_MBUTTONUP) == 1);
        Check("single middle click waits for the double-click window", replays.Count == 0 && triggers == 0);
        hook.ExpirePendingForTest();
        Check("single middle click is replayed once", replays.Count == 1 &&
            replays[0].Button == MouseTriggerHook.ButtonMiddle &&
            replays[0].Point.X == 500 && replays[0].Point.Y == 400);
        Check("replaying a single middle click does not open the palette", triggers == 0);

        Check("double middle click first down is held", Inject(hook, NativeMethods.WM_MBUTTONDOWN) == 1);
        Check("double middle click first up is held", Inject(hook, NativeMethods.WM_MBUTTONUP) == 1);
        Check("double middle click second down triggers",
            Inject(hook, NativeMethods.WM_MBUTTONDOWN) == 1 && triggers == 1);
        Check("double middle click second up is held", Inject(hook, NativeMethods.WM_MBUTTONUP) == 1);
        hook.ExpirePendingForTest();
        Check("double middle click has no stray single-click replay", replays.Count == 1);

        Check("injected middle click passes through",
            Inject(hook, NativeMethods.WM_MBUTTONDOWN, flags: 0x01) == 0 &&
            Inject(hook, NativeMethods.WM_MBUTTONUP, flags: 0x01) == 0);
        Check("injected mouse events never trigger the palette", triggers == 1);

        var replayCountBeforeCancel = replays.Count;
        Check("pending middle click starts again", Inject(hook, NativeMethods.WM_MBUTTONDOWN) == 1);
        Check("left click cancels a pending mouse trigger",
            Inject(hook, NativeMethods.WM_LBUTTONDOWN) == 0);
        hook.ExpirePendingForTest();
        Check("cancelled pending click is not replayed", replays.Count == replayCountBeforeCancel);
        Check("cancelled pending middle up passes", Inject(hook, NativeMethods.WM_MBUTTONUP) == 0);

        Check("non-target side button passes in middle mode",
            Inject(hook, NativeMethods.WM_XBUTTONDOWN, XButtonData(1)) == 0 &&
            Inject(hook, NativeMethods.WM_XBUTTONUP, XButtonData(1)) == 0);
        hook.Dispose();

        var sideReplays = new List<(int Button, NativeMethods.POINT Point)>();
        var sideTriggers = 0;
        var sideHook = new MouseTriggerHook
        {
            SuppressWhenOwnProcessForeground = false,
            UseTimers = false,
            ReplayOverride = (button, point) => sideReplays.Add((button, point))
        };
        sideHook.Configure(MouseTriggers.Side, 360);
        sideHook.SetEnabled(true);
        sideHook.DoubleTapped += () => sideTriggers++;

        Check("side X1 double click triggers",
            Inject(sideHook, NativeMethods.WM_XBUTTONDOWN, XButtonData(1)) == 1 &&
            Inject(sideHook, NativeMethods.WM_XBUTTONUP, XButtonData(1)) == 1 &&
            Inject(sideHook, NativeMethods.WM_XBUTTONDOWN, XButtonData(1)) == 1 &&
            sideTriggers == 1 &&
            Inject(sideHook, NativeMethods.WM_XBUTTONUP, XButtonData(1)) == 1);
        Check("side X1 double click does not replay", sideReplays.Count == 0);

        Check("side X2 single click is held",
            Inject(sideHook, NativeMethods.WM_XBUTTONDOWN, XButtonData(2)) == 1 &&
            Inject(sideHook, NativeMethods.WM_XBUTTONUP, XButtonData(2)) == 1);
        sideHook.ExpirePendingForTest();
        Check("side X2 single click is replayed as X2",
            sideReplays.Count == 1 && sideReplays[0].Button == MouseTriggerHook.ButtonX2);

        Check("different side buttons in sequence are held",
            Inject(sideHook, NativeMethods.WM_XBUTTONDOWN, XButtonData(1)) == 1 &&
            Inject(sideHook, NativeMethods.WM_XBUTTONUP, XButtonData(1)) == 1 &&
            Inject(sideHook, NativeMethods.WM_XBUTTONDOWN, XButtonData(2)) == 1 &&
            Inject(sideHook, NativeMethods.WM_XBUTTONUP, XButtonData(2)) == 1);
        Check("different side buttons do not count as a double click", sideTriggers == 1);
        sideHook.ExpirePendingForTest();
        Check("the second side button is replayed once after a mixed sequence",
            sideReplays.Count == 2 && sideReplays[1].Button == MouseTriggerHook.ButtonX2);
        sideHook.Dispose();
    }
}

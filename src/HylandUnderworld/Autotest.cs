using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MelonLoader.Utils;
using S1API.Console;

namespace HylandUnderworld
{
    /// <summary>
    /// Test-only script runner. If UserData\HylandUnderworld\autotest.txt exists, its lines run once after a save loads:
    /// "wait N" pauses N real seconds, anything else runs as a console command ("hu_next in"). Lines starting with # are skipped.
    /// Delete the file to disable.
    /// </summary>
    internal static class Autotest
    {
        private static readonly Queue<string> _lines = new Queue<string>();
        private static float _resumeAt;

        private static string ScriptPath => Path.Combine(MelonEnvironment.UserDataDirectory, "HylandUnderworld", "autotest.txt");

        // Only a script written just before launch runs (tools/hu-run.ps1), so a leftover file never auto-loads a player's game.
        private static bool ScriptFresh => File.Exists(ScriptPath) && (DateTime.Now - File.GetLastWriteTime(ScriptPath)).TotalMinutes < 10;

        private static bool _autoloadDone;
        private static bool _waitingForCoop;
        private static bool _coopLobbyRequested;
        private static bool _coopLobbyLogged;

        /// <summary>If the script's first line is "autoload", load the last played save once per game launch from the menu.</summary>
        internal static void OnSceneInitialized(string sceneName)
        {
            if (_autoloadDone || sceneName != "Menu" || !ScriptFresh) return;
            var first = File.ReadLines(ScriptPath).Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0 && !l.StartsWith("#"));
            if (first != "autoload" && !(first?.StartsWith("autoload ") ?? false)) return;
            _autoloadDone = true;
            _autoloadAt = UnityEngine.Time.realtimeSinceStartup + 8f; // menu must finish reading save infos first
        }

        private static float _autoloadAt = -1f;
        private static bool _bootMenuCaptured;
        private static float _bootLoadingShotAt = -1f;
        private static int _menuAuditStage;
        private static bool _menuAuditCaptured;

        internal static void MenuTick()
        {
            if (_bootLoadingShotAt >= 0 && UnityEngine.Time.realtimeSinceStartup >= _bootLoadingShotAt && LoadingOpen())
            {
                _bootLoadingShotAt = -1f;
                new HuShotCommand().ExecuteCommand(new List<string> { "ft_boot_loading" });
            }
            if (_autoloadAt < 0 || UnityEngine.Time.realtimeSinceStartup < _autoloadAt) return;
            if (!ScriptFresh) { _autoloadAt = -1f; Log.Warn("Autotest: startup script expired; refusing to load"); return; }
            if (File.ReadAllText(ScriptPath).Contains("# audit-menu") && _menuAuditStage < 5)
            {
                string[] names = { "home", "continue", "newgame", "settings", "story" };
                string current = names[_menuAuditStage];
                if (!_menuAuditCaptured) {
                    new HuShotCommand().ExecuteCommand(new List<string> { "audit_menu_" + current });
                    UiAudit.RunAudit("menu_" + current);
                    _menuAuditCaptured = true; _autoloadAt = UnityEngine.Time.realtimeSinceStartup + 0.6f; return;
                }
                _menuAuditCaptured = false;
                Il2CppScheduleOne.UI.MainMenu.MenuScreen.Current?.Close();
                MainMenu.ClosePanel();
                _menuAuditStage++;
                if (_menuAuditStage < names.Length) MainMenu.DebugOpen(names[_menuAuditStage]);
                _autoloadAt = UnityEngine.Time.realtimeSinceStartup + 2.5f;
                return;
            }
            if (!_bootMenuCaptured && File.ReadAllText(ScriptPath).Contains("# capture-boot"))
            {
                _bootMenuCaptured = true;
                new HuShotCommand().ExecuteCommand(new List<string> { "ft_boot_menu" });
                _autoloadAt = UnityEngine.Time.realtimeSinceStartup + 1f;
                return;
            }
            var lm = Il2CppScheduleOne.Persistence.LoadManager.Instance;
            // Save info is unchanged while the host waits in its menu. Re-reading
            // every second also rebuilds the menu avatar and floods Player.log.
            if (!_waitingForCoop) lm.RefreshSaveInfo();
            var last = Il2CppScheduleOne.Persistence.LoadManager.LastPlayedGame;
            string requested = File.ReadLines(ScriptPath).Select(l => l.Trim()).First(l => l.Length > 0 && !l.StartsWith("#"));
            if (requested.StartsWith("autoload "))
            {
                var options = requested.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                bool waitForGuest = options.Length == 3 && options[2] == "coop";
                if (options.Length < 2 || options.Length > 3 || (options.Length == 3 && !waitForGuest) ||
                    !int.TryParse(options[1], out int slot) || (waitForGuest && slot != 5))
                { _autoloadAt = -1f; Log.Warn("Autotest: invalid explicit save slot; refusing to load"); return; }
                last = Il2CppScheduleOne.Persistence.LoadManager.SaveGames?.FirstOrDefault(s => s != null && s.SaveSlotNumber == slot);
                if (last == null) { _autoloadAt = -1f; Log.Warn($"Autotest: requested slot {slot} missing; refusing fallback"); return; }
                if (waitForGuest && !Net.Coop)
                {
                    // A fresh menu has only the local avatar until the normal
                    // invite route creates its Steam lobby. Use the same game API.
                    if (!_coopLobbyRequested)
                    {
                        _coopLobbyRequested = true;
                        var lobby = UnityEngine.Object.FindObjectOfType<Il2CppScheduleOne.Networking.Lobby>();
                        if (lobby != null && !lobby.IsInLobby) lobby.CreateLobby();
                    }
                    if (!_waitingForCoop) { _waitingForCoop = true; Log.Msg($"Autotest: lobby ready id={Net.LobbyId}; waiting for guest before loading slot 5"); }
                    if (!_coopLobbyLogged && Net.LobbyId != 0)
                    {
                        _coopLobbyLogged = true;
                        Log.Msg($"Autotest: Steam join lobby id={Net.LobbyId} host={Net.Me}");
                    }
                    _autoloadAt = UnityEngine.Time.realtimeSinceStartup + 1f;
                    return;
                }
            }
            _autoloadAt = -1f;
            if (_bootMenuCaptured) _bootLoadingShotAt = UnityEngine.Time.realtimeSinceStartup + 1f;
            Log.Msg($"Autotest: loading last save (slot {(last == null ? "none" : last.SaveSlotNumber.ToString())})");
            if (last != null) lm.StartGame(last, false, true);
        }

        internal static void OnWorldLoaded()
        {
            _lines.Clear();
            if (!ScriptFresh) return;
            foreach (var l in File.ReadAllLines(ScriptPath).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#") && l != "autoload" && !l.StartsWith("autoload ")))
                _lines.Enqueue(l);
            Log.Msg($"Autotest: {_lines.Count} steps from {ScriptPath}");
            _resumeAt = UnityEngine.Time.realtimeSinceStartup + 5f; // let the world settle
        }

        private static bool LoadingOpen() { try { var ls = Il2CppScheduleOne.UI.LoadingScreen.Instance; return ls != null && ls.IsOpen; } catch { return false; } }

        // Live commands for testing in a running game: write mod commands (hu_* / wait) to live.txt; they run once and the file is deleted.
        private static string LivePath => Path.Combine(MelonEnvironment.UserDataDirectory, "HylandUnderworld", "live.txt");
        private static float _nextLive;
        private static void PollLive()
        {
            if (_lines.Count > 0 || UnityEngine.Time.realtimeSinceStartup < _nextLive) return;
            _nextLive = UnityEngine.Time.realtimeSinceStartup + 2f;
            try
            {
                if (!File.Exists(LivePath)) return;
                bool fresh = (DateTime.Now - File.GetLastWriteTime(LivePath)).TotalMinutes < 2;
                var lines = File.ReadAllLines(LivePath); File.Delete(LivePath);
                if (!fresh) return;
                foreach (var l in lines.Select(l => l.Trim()).Where(l => l.StartsWith("hu_") || l.StartsWith("wait "))) _lines.Enqueue(l);
                Log.Msg($"Live: {_lines.Count} command(s) queued");
                _resumeAt = 0f;
            }
            catch (Exception e) { Log.Err("Live", e); }
        }

        internal static void Tick()
        {
            PollLive();
            if (_lines.Count == 0 || UnityEngine.Time.realtimeSinceStartup < _resumeAt) return;
            if (_lines.Peek().Split(' ')[0] is "pause" or "phone" or "phone_app" or "phone_msgs" or "phone_counter" or "toast" or "disc_open" && LoadingOpen()) return; // never run UI debug steps while the loading screen is up
            var line = _lines.Dequeue();
            if (line.Trim() == "questdemo") line = "hu_act2"; // forces Act 2 so a mod quest shows on the HUD
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
            if (parts[0] == "wait" && parts.Count > 1 && float.TryParse(parts[1], out var secs))
            {
                _resumeAt = UnityEngine.Time.realtimeSinceStartup + secs;
                if (_lines.Count == 0) Log.Msg("Autotest: done");
                return;
            }
            Log.Msg($"Autotest> {line}");
            if (parts[0] is "phone" or "phone_app" or "phone_msgs" or "phone_counter" or "toast") { PhoneStyle.Debug(parts.ToArray()); _resumeAt = UnityEngine.Time.realtimeSinceStartup + 1f; return; }
            if (parts[0] == "close_dialogue") { UiAudit.CloseOverlayDialogue(); _resumeAt = UnityEngine.Time.realtimeSinceStartup + 0.4f; return; }
            if (parts[0] == "disc_open") { Discoveries.DebugOpen(); _resumeAt = UnityEngine.Time.realtimeSinceStartup + 3f; return; }
            if (parts[0] == "turf_open") { TurfMapApp.DebugOpen(); _resumeAt = UnityEngine.Time.realtimeSinceStartup + 2.5f; return; }
            if (parts[0] == "mixbook_open") { MixBookApp.DebugOpen(parts.Count > 1 ? parts[1] : "all"); _resumeAt = UnityEngine.Time.realtimeSinceStartup + 2.5f; return; }
            if (parts[0] == "calc_open") { PriceCalcApp.DebugOpen(); _resumeAt = UnityEngine.Time.realtimeSinceStartup + 2.5f; return; }
            if (parts[0] == "crew_open") { CrewOpsApp.DebugOpen(); _resumeAt = UnityEngine.Time.realtimeSinceStartup + 2.5f; return; }
            if (parts[0] == "settings_open") { Il2CppScheduleOne.UI.Phone.Phone.Instance?.SetIsOpen(true); PhoneStyle.Schedule(1.2f, () => { ModSettingsApp.Inst?.OpenApp(); ModSettingsApp.Inst?.Refresh(); }); _resumeAt = UnityEngine.Time.realtimeSinceStartup + 2.5f; return; }
            if (parts[0] == "fold") { HudFold.Toggle(); return; }
            if (parts[0] == "banner") { QuestHud.ShowBanner(); return; }
            if (parts[0] == "ending") { EndingCard.Show("THE QUIET EXIT", "You walked away with the money and the town never learned your name. Vince still texts on your birthday."); return; }
            if (parts[0] == "pause") { PauseStyle.DebugPause(); _resumeAt = UnityEngine.Time.realtimeSinceStartup + 1f; return; }
            if (parts[0] == "resume") { HuAuditCommand.ResumeIfPaused(); _resumeAt = UnityEngine.Time.realtimeSinceStartup + 1f; return; }
            if (parts[0] == "phone_close") { Il2CppScheduleOne.UI.Phone.Phone.Instance?.SetIsOpen(false); _resumeAt = UnityEngine.Time.realtimeSinceStartup + 1f; return; }
            var cmd = Commands.FirstOrDefault(c => c.CommandWord == parts[0]);
            if (cmd == null) { Log.Warn($"Autotest: unknown command {parts[0]}"); return; }
            try { cmd.ExecuteCommand(parts.Skip(1).ToList()); }
            catch (Exception e) { Log.Err("Autotest " + line, e); }
            _resumeAt = UnityEngine.Time.realtimeSinceStartup + 1f;
            if (_lines.Count == 0) Log.Msg("Autotest: done");
        }

        private static readonly BaseConsoleCommand[] Commands =
        {
            new HuBodyCommand(), new HuStateCommand(), new HuCaseCommand(), new HuAct1Command(), new HuSaveCommand(), new HuNextCommand(),
            new HuAct2Command(), new HuNext2Command(), new HuEventCommand(), new HuDayCommand(), new HuDiagCommand(), new HuAct3Command(), new HuNext3Command(), new HuAct4Command(), new HuNext4Command(), new HuAct5Command(), new HuNext5Command(), new HuAct6Command(), new HuNext6Command(), new HuRollCommand(), new HuCashCommand(), new HuHourCommand(), new HuKnockRatCommand(), new HuSeedCommand(), new HuVariantsCommand(), new HuDealCommand(), new HuSeventCommand(), new HuPosCommand(), new HuTpCommand(), new HuTalkCommand(), new HuActorsCommand(), new HuDownCommand(), new HuLabCommand(), new HuGiveCommand(), new HuRaidCommand(), new HuJobCommand(), new HuPlugsCommand(), new HuPlugCommand(), new HuMixCommand(), new HuDtCommand(), new HuIconsCommand(), new HuLookCommand(), new HuShotCommand(), new HuUiDumpCommand(), new HuDiscCommand(), new HuNeedsCommand(), new HuHintCommand(),
            new HuSettingsCommand(), new HuPinsCommand(), new HuMixBookCommand(), new HuCalcCommand(), new HuCustCommand(),
            new HuRivalCommand(), new HuTurfCommand(), new HuSnitchCommand(), new HuBurnerCommand(),
            new HuCheckpointCommand(), new HuOdCommand(), new HuStashCommand(), new HuParanoiaCommand(), new HuRaveCommand(), new HuCrewCommand(),
            new HuUiAuditCommand(), new HuUiScaleCommand(), new HuResCommand(), new HuTimeCommand(), new HuCoopCommand(), new HuAuditCommand(),
        };
    }
}





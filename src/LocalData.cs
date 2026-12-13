using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace GPTVoiceWindows
{
    internal sealed class Preferences
    {
        public uint HotkeyModifiers { get; set; }
        public uint HotkeyKey { get; set; }
        public bool HoldToTalk { get; set; }
        public bool AutoPaste { get; set; }
        public bool BottomPill { get; set; }
        public bool Sounds { get; set; }
        public bool SetupComplete { get; set; }
        public int Theme { get; set; }
        public int Accent { get; set; }

        public Preferences()
        {
            HotkeyModifiers = Shortcut.Default.Modifiers;
            HotkeyKey = Shortcut.Default.Key;
            HoldToTalk = true;
            AutoPaste = true;
        }

        internal Shortcut Shortcut { get { return new Shortcut(HotkeyModifiers, HotkeyKey); } }
    }

    internal sealed class HistoryEntry
    {
        public string Text { get; set; }
        public DateTime TimeUtc { get; set; }
        public string Delivery { get; set; }
        public string App { get; set; }

        internal string Description
        {
            get { return TimeUtc.ToLocalTime().ToString("g") + "  ·  " + (App ?? Delivery); }
        }
    }

    internal sealed class HistoryDocument
    {
        public int Version { get; set; }
        public List<HistoryEntry> Entries { get; set; }

        public HistoryDocument()
        {
            Version = 1;
            Entries = new List<HistoryEntry>();
        }
    }

    internal sealed class LocalData
    {
        internal static readonly string DefaultFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GPT Voice Windows");
        private readonly string settingsPath, historyPath;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        private readonly HistoryDocument history = new HistoryDocument();
        private readonly bool unreadableHistory;
        internal readonly Preferences Preferences = new Preferences();
        internal string HistoryError { get; private set; }
        internal bool CanRetryHistory { get { return HistoryError != null && !unreadableHistory; } }
        internal List<HistoryEntry> Entries { get { return history.Entries; } }

        internal LocalData(string folder)
        {
            settingsPath = Path.Combine(folder, "settings.json");
            historyPath = Path.Combine(folder, "history.json");
            try { Preferences = Read<Preferences>(settingsPath) ?? Preferences; }
            catch (Exception error) { if (!IsFileError(error)) throw; }
            try
            {
                if (File.Exists(historyPath))
                {
                    var stored = Read<HistoryDocument>(historyPath);
                    if (stored == null || stored.Version != 1 || stored.Entries == null ||
                        stored.Entries.Exists(entry => entry == null || string.IsNullOrWhiteSpace(entry.Text)))
                        throw new InvalidDataException();
                    history = stored;
                }
            }
            catch (Exception error)
            {
                if (!IsFileError(error)) throw;
                unreadableHistory = true;
                HistoryError = "The history file could not be read. It has been kept in the app data folder.";
            }
        }

        internal bool SaveSettings()
        {
            try { Save(settingsPath, Preferences); return true; }
            catch (Exception error) { if (!IsFileError(error)) throw; return false; }
        }

        internal void SaveHistory()
        {
            if (unreadableHistory) return;
            try { Save(historyPath, history); HistoryError = null; }
            catch (Exception error)
            {
                if (!IsFileError(error)) throw;
                HistoryError = "History could not be saved. Select Retry save while GPT Voice is open.";
            }
        }

        private T Read<T>(string path) where T : class
        {
            return File.Exists(path) ? json.Deserialize<T>(File.ReadAllText(path)) : null;
        }

        private void Save(string path, object value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temporary = path + ".tmp";
            try
            {
                File.WriteAllText(temporary, json.Serialize(value));
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally
            {
                try { File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static bool IsFileError(Exception error)
        {
            return error is IOException || error is UnauthorizedAccessException ||
                error is ArgumentException || error is InvalidOperationException || error is InvalidDataException;
        }
    }
}

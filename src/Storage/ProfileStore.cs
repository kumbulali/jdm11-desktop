using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using Jdm11Control.Protocol;

namespace Jdm11Control.Storage
{
    public class AppDataState
    {
        public string Language { get; set; }
        public List<MouseProfile> Profiles { get; set; }
        public List<MacroDefinition> Macros { get; set; }

        public AppDataState()
        {
            Language = "tr_TR";
            Profiles = new List<MouseProfile>();
            Macros = new List<MacroDefinition>();
        }
    }

    public class ProfileStore
    {
        private readonly string _primaryPath;
        private readonly string _fallbackPath;
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer { MaxJsonLength = 10485760 };

        public string ActiveFilePath { get; private set; }

        public ProfileStore(string primaryPath, string fallbackPath)
        {
            _primaryPath = primaryPath;
            _fallbackPath = fallbackPath;
            ActiveFilePath = primaryPath;
        }

        public static ProfileStore CreateDefault()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string primary = Path.Combine(exeDir, "jdm11_data.json");
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string fallback = Path.Combine(Path.Combine(appData, "JDM11Control"), "jdm11_data.json");
            return new ProfileStore(primary, fallback);
        }

        public AppDataState Load()
        {
            bool hasPrimary = File.Exists(_primaryPath);
            bool hasFallback = File.Exists(_fallbackPath);
            string pathToRead = null;
            if (hasPrimary && hasFallback)
            {
                pathToRead = File.GetLastWriteTimeUtc(_fallbackPath) > File.GetLastWriteTimeUtc(_primaryPath)
                    ? _fallbackPath
                    : _primaryPath;
            }
            else if (hasPrimary)
            {
                pathToRead = _primaryPath;
            }
            else if (hasFallback)
            {
                pathToRead = _fallbackPath;
            }

            AppDataState state = null;

            if (pathToRead != null)
            {
                try
                {
                    string raw = File.ReadAllText(pathToRead, Encoding.UTF8);
                    state = _json.Deserialize<AppDataState>(raw);
                    ActiveFilePath = pathToRead;
                }
                catch
                {
                    state = null;
                }
            }

            if (state == null) state = new AppDataState();
            if (string.IsNullOrEmpty(state.Language)) state.Language = "tr_TR";
            if (state.Profiles == null) state.Profiles = new List<MouseProfile>();
            if (state.Macros == null) state.Macros = new List<MacroDefinition>();

            if (state.Profiles.Count == 0)
            {
                state.Profiles.Add(CreateDefaultProfile());
            }

            bool anyActive = false;
            for (int i = 0; i < state.Profiles.Count; i++)
            {
                NormalizeProfile(state.Profiles[i]);
                if (state.Profiles[i].Active) anyActive = true;
            }
            if (!anyActive && state.Profiles.Count > 0)
                state.Profiles[0].Active = true;

            return state;
        }

        public void Save(AppDataState state)
        {
            if (state == null) return;
            string json = _json.Serialize(state);

            if (TryWriteFile(_primaryPath, json))
            {
                ActiveFilePath = _primaryPath;
                return;
            }
            if (TryWriteFile(_fallbackPath, json))
            {
                ActiveFilePath = _fallbackPath;
                return;
            }
            throw new IOException("Unable to save settings to either primary or fallback path.");
        }

        public void ExportProfile(MouseProfile profile, string filePath)
        {
            if (profile == null) throw new ArgumentNullException("profile");
            string json = _json.Serialize(profile);
            File.WriteAllText(filePath, json, Encoding.UTF8);
        }

        public MouseProfile ImportProfile(string filePath)
        {
            string raw = File.ReadAllText(filePath, Encoding.UTF8);
            MouseProfile profile = _json.Deserialize<MouseProfile>(raw);
            if (profile == null || profile.Config == null || profile.MouseKeys == null || profile.MouseKeys.Count < 6)
                throw new InvalidDataException("Invalid JDM11 profile JSON.");
            NormalizeProfile(profile);
            return profile;
        }

        private static bool TryWriteFile(string path, string content)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(path, content, Encoding.UTF8);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static MouseProfile CreateDefaultProfile()
        {
            MouseProfile p = new MouseProfile();
            p.Name = "onboardConfig";
            p.Active = true;
            p.MouseKeys = new List<MouseKeyMapping>(Jdm11Constants.CreateDefaultMouseKeys());
            p.Config = Jdm11Constants.CreateDefaultConfig();
            p.DpiColors = (string[])Jdm11Constants.DefaultDpiColors.Clone();
            return p;
        }

        private static void NormalizeProfile(MouseProfile p)
        {
            if (p.Config == null) p.Config = Jdm11Constants.CreateDefaultConfig();
            if (p.Config.DpiValues == null || p.Config.DpiValues.Length < 6)
                p.Config.DpiValues = Jdm11Constants.CreateDefaultConfig().DpiValues;
            for (int i = 0; i < 6; i++)
            {
                int v = p.Config.DpiValues[i];
                if (v < 200) v = 200;
                if (v > 24000) v = 24000;
                p.Config.DpiValues[i] = v;
            }
            if (p.Config.DpiCount < 1) p.Config.DpiCount = 1;
            if (p.Config.DpiCount > 6) p.Config.DpiCount = 6;
            if (p.Config.DpiIndex < 0) p.Config.DpiIndex = 0;
            if (p.Config.DpiIndex >= p.Config.DpiCount) p.Config.DpiIndex = p.Config.DpiCount - 1;
            if (p.Config.ReportRate < 0) p.Config.ReportRate = 0;
            if (p.Config.ReportRate > 3) p.Config.ReportRate = 3;
            if (p.Config.ScrollFlag < 0 || p.Config.ScrollFlag > 1) p.Config.ScrollFlag = 0;

            if (p.MouseKeys == null || p.MouseKeys.Count < 6)
                p.MouseKeys = new List<MouseKeyMapping>(Jdm11Constants.CreateDefaultMouseKeys());
            if (p.DpiColors == null || p.DpiColors.Length < 6)
                p.DpiColors = (string[])Jdm11Constants.DefaultDpiColors.Clone();
        }
    }
}

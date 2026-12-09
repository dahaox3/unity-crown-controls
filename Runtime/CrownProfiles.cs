using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityCrown
{
    public sealed partial class TouchControls
    {
        [Serializable] sealed class ProfileEntry
        {
            public int id;
            public string name;
        }
        [Serializable] sealed class ProfileIndex
        {
            public List<ProfileEntry> entries = new List<ProfileEntry>();
        }
        [Serializable] sealed class SharedProfile
        {
            public string format, name, layoutJson;
        }
        const string ShareFormat = "unity-crown-layout-v2";
        ProfileIndex profileIndex;
        string exportedProfile;

        void InitializeProfiles()
        {
            string json = PlayerPrefs.GetString(preference + "profiles", "");
            if (json.Length > 0)
            {
                try { profileIndex = JsonUtility.FromJson<ProfileIndex>(json); }
                catch (ArgumentException) { profileIndex = null; }
            }
            if (profileIndex == null || profileIndex.entries == null) profileIndex = new ProfileIndex();
            var known = new HashSet<int>();
            profileIndex.entries.RemoveAll(e => e == null || e.id < 0 || !known.Add(e.id) || !ValidName(e.name));
            if (profileIndex.entries.Count == 0)
            {
                profileIndex.entries.Add(new ProfileEntry {id = 0, name = "双手布局"});
                profileIndex.entries.Add(new ProfileEntry {id = 1, name = "单手布局"});
            }
            profile = PlayerPrefs.GetInt(preference + "active", 0);
            if (!profileIndex.entries.Exists(e => e.id == profile)) profile = profileIndex.entries[0].id;
            profiles[profile] = LoadProfile(profile);
        }

        static bool ValidName(string name)
        {
            return !string.IsNullOrEmpty(name) && name.Trim().Length != 0 && name.Length <= 48 &&
                   !Array.Exists(name.ToCharArray(), char.IsControl);
        }
        void ActivateProfile(int id)
        {
            ReleaseAll(true);
            closedGroups.Clear();
            draft = null;
            pendingPlace = selected = "";
            profile = id;
            if (!profiles.ContainsKey(id)) profiles[id] = LoadProfile(id);
            PlayerPrefs.SetString(preference + "profiles", JsonUtility.ToJson(profileIndex));
            Persist();
            Rebuild();
        }
        void AddProfile(string name, CrownLayout layout)
        {
            int id = 2;
            while (profileIndex.entries.Exists(e => e.id == id)) id++;
            profileIndex.entries.Add(new ProfileEntry {id = id, name = name});
            profiles[id] = layout;
            ActivateProfile(id);
        }
        bool ProfileCommand(string command, ref string error)
        {
            exportedProfile = "";
            if (!command.StartsWith("profile", StringComparison.Ordinal)) return false;
            if (draft != null) { error = "请先保存或取消当前布局"; return true; }
            int separator = command.IndexOf(':');
            string arg = separator < 0 ? "" : command.Substring(separator + 1);
            string action = separator < 0 ? command : command.Substring(0, separator);
            var current = profileIndex.entries.Find(e => e.id == profile);
            switch (action)
            {
                case "profile0":
                case "profile1":
                case "profile":
                    int id;
                    if (action != "profile") arg = action.Substring(7);
                    if (int.TryParse(arg, out id) && profileIndex.entries.Exists(e => e.id == id)) ActivateProfile(id);
                    else error = "找不到该配置";
                    break;
                case "profileCopy":
                case "profileNew":
                case "profileRename":
                    arg = arg.Trim();
                    if (!ValidName(arg)) { error = "请输入 1 到 48 个字符的配置名称"; break; }
                    if (action == "profileRename") { current.name = arg; ActivateProfile(profile); }
                    else AddProfile(arg, action == "profileCopy" ? Active.Copy() : new CrownLayout());
                    break;
                case "profileDelete":
                    if (profileIndex.entries.Count == 1) { error = "至少保留一个配置"; break; }
                    int index = profileIndex.entries.IndexOf(current);
                    profileIndex.entries.RemoveAt(index);
                    ActivateProfile(profileIndex.entries[Math.Min(index, profileIndex.entries.Count - 1)].id);
                    profiles.Remove(current.id);
                    PlayerPrefs.DeleteKey(preference + current.id + ".layout");
                    PlayerPrefs.Save();
                    break;
                case "profileExport":
                    exportedProfile = JsonUtility.ToJson(new SharedProfile {
                        format = ShareFormat, name = current.name, layoutJson = JsonUtility.ToJson(Active)
                    });
                    break;
                case "profileImport":
                    if (arg.Length == 0 || arg.Length > 262144) { error = "配置为空或超过 256 KiB"; break; }
                    try
                    {
                        var data = JsonUtility.FromJson<SharedProfile>(arg);
                        CrownLayout layout;
                        if (data == null || data.format != ShareFormat || !ValidName(data.name) ||
                            !ParseLayout(data.layoutJson,out layout,out error)) { error = "无效的 Unity 王冠配置"; break; }
                        AddProfile(data.name.Trim(), layout);
                    }
                    catch (ArgumentException) { error = "配置 JSON 格式有误"; }
                    break;
                default: return false;
            }
            return true;
        }
        void FillProfiles(CrownState state)
        {
            state.profileNames = profileIndex.entries.ConvertAll(e => e.name).ToArray();
            state.profileIds = profileIndex.entries.ConvertAll(e => e.id).ToArray();
            state.profileJson = exportedProfile ?? "";
            exportedProfile = "";
        }
    }
}

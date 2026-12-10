using System;
using System.Collections.Generic;
using UnityEngine;

namespace Beambloom
{
    public enum Language { Turkish, English }

    /// <summary>
    /// Tiny string table for the UI (Turkish / English). The choice is saved; the first launch follows the device language.
    /// </summary>
    public static class Loc
    {
        const string Key = "beambloom.language";

        public static event Action Changed;

        static readonly Dictionary<string, (string tr, string en)> Table = new()
        {
            ["play"] = ("OYNA", "PLAY"),
            ["level"] = ("SEVİYE {0}", "LEVEL {0}"),
            ["levels"] = ("SEVİYELER", "LEVELS"),
            ["settings"] = ("AYARLAR", "SETTINGS"),
            ["realms"] = ("DİYARLAR", "REALMS"),
            ["comingSoon"] = ("YAKINDA", "COMING SOON"),
            ["world.space"] = ("UZAY BAHÇESİ", "SPACE GARDEN"),
            ["sfx"] = ("SES EFEKTLERİ", "SOUND EFFECTS"),
            ["music"] = ("MÜZİK", "MUSIC"),
            ["language"] = ("DİL", "LANGUAGE"),
            ["turkish"] = ("TÜRKÇE", "TÜRKÇE"),
            ["english"] = ("ENGLISH", "ENGLISH"),
        };

        static Language? current;
        static bool overridden;

#if UNITY_EDITOR || DEVELOPMENT_BUILD || UNITY_STANDALONE
        /// <summary>PC test hook: -bblang en|tr shows that language without touching the saved choice.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            string arg = AutoTest.GetArg("-bblang");
            if (arg == null) return;
            current = arg == "en" ? Language.English : Language.Turkish;
            overridden = true;
        }
#endif

        public static Language Current
        {
            get
            {
                if (current == null)
                {
                    if (PlayerPrefs.HasKey(Key)) current = (Language)PlayerPrefs.GetInt(Key);
                    else current = Application.systemLanguage == SystemLanguage.Turkish ? Language.Turkish : Language.English;
                }
                return current.Value;
            }
            set
            {
                if (current == value) return;
                current = value;
                if (!overridden)
                {
                    PlayerPrefs.SetInt(Key, (int)value);
                    PlayerPrefs.Save();
                }
                Changed?.Invoke();
            }
        }

        public static string T(string key)
        {
            if (!Table.TryGetValue(key, out var s)) return key;
            return Current == Language.Turkish ? s.tr : s.en;
        }

        public static string T(string key, object arg) => string.Format(T(key), arg);
    }
}

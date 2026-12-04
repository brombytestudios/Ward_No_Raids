// Ward No Raids: Raids (Valheims Zufallsereignisse) starten nicht an Spielern, die im Umkreis eines Wards stehen.
// Valheim 1.0.32: Nur der Server (RandEventSystem.UpdateRandomEvent, ZNet.IsServer) waehlt Raids. Moegliche Orte
// liefert RandEventSystem.GetValidEventPoints(ev, Spielerdaten): jede Spielerposition, die Biom- und Basis-Pruefung
// besteht. Ein Harmony-Postfix entfernt daraus alle Positionen im Ward-Umkreis. Bleibt keine uebrig, gilt der Raid
// als nicht moeglich (GetPossibleRandomEvents) und startet nicht. Das gilt auch fuer eigenstaendige Ereignisse.
// Die Wards liest der Server aus den ZDOs, weil ein Dedicated Server Spielerbasen nicht als Objekte geladen hat.
// Gehoert nur auf den Server (bzw. den Host eines gehosteten Spiels). Gebaut mit csc (.NET Framework 4, C# 5):
// Tools\WardNoRaids\Build-WardNoRaids.ps1
using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Senfdeckel.WardNoRaids
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class WardNoRaidsPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "senfdeckel.wardnoraids";
        public const string PluginName = "Ward No Raids";
        public const string PluginVersion = "1.0.0";
        const float CacheSeconds = 10f;
        const float FallbackRadius = 32f;

        struct Ward
        {
            public Vector3 Pos;
            public float Radius;
        }

        static ManualLogSource log;
        static ConfigEntry<bool> cfgEnabled;
        static ConfigEntry<string> cfgWards;
        static ConfigEntry<float> cfgRadius;
        static ConfigEntry<bool> cfgOnlyActive;
        static ConfigEntry<bool> cfgLog;

        static readonly List<Ward> wards = new List<Ward>();
        static readonly List<ZDO> found = new List<ZDO>();
        static Dictionary<string, float> wardTypes;
        static float cacheTime = -1000f;
        static bool loggedTypes;
        static bool warnedNoTypes;
        static bool warnedError;

        void Awake()
        {
            log = Logger;
            cfgEnabled = Config.Bind("Raids", "Enabled", true, "An: Raids starten nicht an Spielern im Umkreis eines Wards.");
            cfgWards = Config.Bind("Raids", "Wards", "",
                "Prefab-Namen der Wards, durch Komma getrennt. Leer = automatisch alle Bauteile mit Ward-Funktion " +
                "(PrivateArea, Vanilla: guard_stone).");
            cfgRadius = Config.Bind("Raids", "Radius", 0f,
                new ConfigDescription("Schutzradius in Metern. 0 = Radius des Wards selbst (Vanilla-Ward: 32 m).",
                    new AcceptableValueRange<float>(0f, 500f)));
            cfgOnlyActive = Config.Bind("Raids", "Only active wards", true,
                "An: nur eingeschaltete Wards schuetzen. Aus: auch ausgeschaltete.");
            cfgLog = Config.Bind("Raids", "Log", true, "Ins Log schreiben, wenn ein Ward einen Raid verhindert.");
            cfgWards.SettingChanged += delegate { wardTypes = null; loggedTypes = false; cacheTime = -1000f; };
            cfgRadius.SettingChanged += delegate { cacheTime = -1000f; };
            cfgOnlyActive.SettingChanged += delegate { cacheTime = -1000f; };

            var target = AccessTools.Method(typeof(RandEventSystem), "GetValidEventPoints");
            if (target == null)
            {
                Logger.LogWarning("RandEventSystem.GetValidEventPoints nicht gefunden (anderes Valheim-Update?). Raids bleiben unveraendert.");
                return;
            }
            new Harmony(PluginGuid).Patch(target, null, new HarmonyMethod(typeof(WardNoRaidsPlugin), "ValidPointsPostfix"));
            Logger.LogInfo("Aktiv: keine Raids im Umkreis von Wards (Radius " +
                           (cfgRadius.Value > 0f ? cfgRadius.Value + " m" : "des Wards") +
                           ", nur eingeschaltete Wards: " + cfgOnlyActive.Value + ")");
        }

        static void ValidPointsPostfix(RandomEvent ev, List<Vector3> __result)
        {
            try
            {
                if (!cfgEnabled.Value || __result == null || __result.Count == 0) return;
                RefreshWards();
                if (wards.Count == 0) return;
                int before = __result.Count;
                __result.RemoveAll(InsideWard);
                int removed = before - __result.Count;
                if (removed > 0 && cfgLog.Value)
                    log.LogInfo("Raid " + (ev != null ? ev.m_name : "?") + " verhindert: " + removed + " von " + before +
                                " Spielerposition(en) im Ward-Bereich" +
                                (__result.Count == 0 ? ", keine andere Stelle moeglich" : ""));
            }
            catch (Exception e)
            {
                if (!warnedError)
                {
                    warnedError = true;
                    log.LogWarning("Fehler bei der Ward-Pruefung (Raids bleiben dann unveraendert): " + e.GetType().Name + ": " + e.Message);
                }
            }
        }

        static bool InsideWard(Vector3 p)
        {
            for (int i = 0; i < wards.Count; i++)
            {
                float dx = p.x - wards[i].Pos.x;
                float dz = p.z - wards[i].Pos.z;
                float r = wards[i].Radius;
                if (dx * dx + dz * dz <= r * r) return true;
            }
            return false;
        }

        static void RefreshWards()
        {
            if (Time.time - cacheTime < CacheSeconds) return;
            cacheTime = Time.time;
            wards.Clear();
            if (ZDOMan.instance == null) return;
            Dictionary<string, float> types = WardTypes();
            foreach (KeyValuePair<string, float> type in types)
            {
                found.Clear();
                int index = 0;
                int rounds = 0;
                while (!ZDOMan.instance.GetAllZDOsWithPrefabIterative(type.Key, found, ref index))
                    if (++rounds > 1000000) break;
                float radius = cfgRadius.Value > 0f ? cfgRadius.Value : type.Value;
                for (int i = 0; i < found.Count; i++)
                {
                    ZDO zdo = found[i];
                    if (zdo == null) continue;
                    if (cfgOnlyActive.Value && !zdo.GetBool(ZDOVars.s_enabled, false)) continue;
                    Ward w;
                    w.Pos = zdo.GetPosition();
                    w.Radius = radius;
                    wards.Add(w);
                }
            }
            found.Clear();
        }

        static Dictionary<string, float> WardTypes()
        {
            if (wardTypes != null && wardTypes.Count > 0) return wardTypes;
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string part in (cfgWards.Value ?? string.Empty).Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                names.Add(part.Trim());
            var types = new Dictionary<string, float>(StringComparer.Ordinal);
            if (ZNetScene.instance != null)
            {
                foreach (GameObject prefab in ZNetScene.instance.m_prefabs)
                {
                    if (prefab == null) continue;
                    PrivateArea area = prefab.GetComponent<PrivateArea>();
                    bool wanted = names.Count > 0 ? names.Contains(prefab.name) : area != null;
                    if (wanted) types[prefab.name] = area != null && area.m_radius > 0f ? area.m_radius : FallbackRadius;
                }
            }
            wardTypes = types;
            if (types.Count > 0 && !loggedTypes)
            {
                loggedTypes = true;
                var parts = new List<string>();
                foreach (KeyValuePair<string, float> type in types) parts.Add(type.Key + " (" + type.Value + " m)");
                log.LogInfo("Wards erkannt: " + string.Join(", ", parts.ToArray()));
            }
            else if (types.Count == 0 && ZNetScene.instance != null && !warnedNoTypes)
            {
                warnedNoTypes = true;
                log.LogWarning("Keine Ward-Prefabs gefunden" + (names.Count > 0 ? " (Liste: " + cfgWards.Value + ")" : "") + ". Raids bleiben unveraendert.");
            }
            return types;
        }
    }
}

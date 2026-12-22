using System;
using System.Collections.Generic;
using UnityEngine;

public enum AchIcon { Check, Shield, Star, Eye, Paper, Archive, Bullet, Cross, Wave, Mouth, Tape, Coin, Cup, Chair, Bolt }

public class AchDef
{
    public string id, title, desc;
    public int goal;
    public bool secret;
    public AchIcon icon;
    public Color color;

    public AchDef(string id, string title, string desc, int goal, bool secret, AchIcon icon, Color color)
    {
        this.id = id;
        this.title = title;
        this.desc = desc;
        this.goal = goal;
        this.secret = secret;
        this.icon = icon;
        this.color = color;
    }
}

public static class Achievements
{
    public static event Action<AchDef> Unlocked;

    public static readonly AchDef[] All =
    {
        new AchDef("first_verdict", "First Verdict", "Make your first correct verdict.", 1, false, AchIcon.Check, new Color(0.431f, 0.561f, 0.306f)),
        new AchDef("clean_sheet", "Clean Sheet", "Finish all 5 days with zero mistakes.", 1, false, AchIcon.Shield, new Color(0.498f, 0.478f, 0.376f)),
        new AchDef("case_closed", "Case Closed", "Make it through all 5 days.", 1, false, AchIcon.Star, new Color(0.788f, 0.557f, 0.165f)),
        new AchDef("sharp_eye", "Sharp Eye", "Catch 10 tells during interrogations.", 10, false, AchIcon.Eye, new Color(0.557f, 0.29f, 0.224f)),
        new AchDef("paper_trail", "Paper Trail", "Cite 10 real dossier contradictions.", 10, false, AchIcon.Paper, new Color(0.788f, 0.557f, 0.165f)),
        new AchDef("record_keeper", "Record Keeper", "Verify 10 dossier records.", 10, false, AchIcon.Archive, new Color(0.498f, 0.478f, 0.376f)),
        new AchDef("hired_gun", "Hired Gun", "Eliminate 5 replicants.", 5, false, AchIcon.Bullet, new Color(0.557f, 0.29f, 0.224f)),
        new AchDef("golden_ear", "Golden Ear", "Lock the voice signal 3 times.", 3, false, AchIcon.Wave, new Color(0.788f, 0.557f, 0.165f)),
        new AchDef("gone_quiet", "Gone Quiet", "Push a suspect until they shut down.", 1, false, AchIcon.Mouth, new Color(0.09f, 0.09f, 0.071f)),
        new AchDef("tape_hoarder", "Tape Hoarder", "Buy 5 cassettes.", 5, false, AchIcon.Tape, new Color(0.788f, 0.557f, 0.165f)),
        new AchDef("fat_wallet", "Fat Wallet", "End a day with $400 or more.", 1, false, AchIcon.Coin, new Color(0.431f, 0.561f, 0.306f)),
        new AchDef("wrong_man", "Wrong Man", "Shoot an innocent human.", 1, true, AchIcon.Cross, new Color(0.557f, 0.29f, 0.224f)),
        new AchDef("coffee_addict", "Coffee Addict", "Check the thermos 10 times.", 10, true, AchIcon.Cup, new Color(0.788f, 0.557f, 0.165f)),
        new AchDef("wrong_seat", "Wrong Seat", "Try to sit in the suspect's chair.", 1, true, AchIcon.Chair, new Color(0.788f, 0.557f, 0.165f)),
        new AchDef("dry_fire", "Dry Fire", "Pull the trigger on an empty revolver.", 1, true, AchIcon.Bolt, new Color(0.09f, 0.09f, 0.071f))
    };

    private static readonly Dictionary<string, AchDef> Map = new Dictionary<string, AchDef>();
    private static readonly Dictionary<string, long> Times = new Dictionary<string, long>();
    private static readonly Dictionary<string, int> Prog = new Dictionary<string, int>();
    private static bool _loaded;

    private static string UKey(string id) { return "ach.u." + id; }
    private static string PKey(string id) { return "ach.p." + id; }

    private static void Load()
    {
        if (_loaded) return;
        _loaded = true;
        Map.Clear();
        Times.Clear();
        Prog.Clear();
        foreach (AchDef d in All)
        {
            Map[d.id] = d;
            long t;
            if (long.TryParse(PlayerPrefs.GetString(UKey(d.id), ""), out t)) Times[d.id] = t;
            int p = PlayerPrefs.GetInt(PKey(d.id), 0);
            if (p > 0) Prog[d.id] = p;
        }
    }

    public static bool IsUnlocked(string id)
    {
        Load();
        return Times.ContainsKey(id);
    }

    public static long UnlockTime(string id)
    {
        Load();
        long t;
        return Times.TryGetValue(id, out t) ? t : 0L;
    }

    public static int Progress(string id)
    {
        Load();
        int p;
        return Prog.TryGetValue(id, out p) ? p : 0;
    }

    public static int UnlockedCount
    {
        get
        {
            Load();
            return Times.Count;
        }
    }

    public static void Unlock(string id)
    {
        Load();
        AchDef d;
        if (!Map.TryGetValue(id, out d) || Times.ContainsKey(id)) return;
        long t = DateTime.Now.Ticks;
        Times[id] = t;
        Prog[id] = d.goal;
        PlayerPrefs.SetString(UKey(id), t.ToString());
        PlayerPrefs.SetInt(PKey(id), d.goal);
        PlayerPrefs.Save();
        if (Unlocked != null) Unlocked(d);
    }

    public static void Add(string id, int n = 1)
    {
        Load();
        AchDef d;
        if (!Map.TryGetValue(id, out d) || Times.ContainsKey(id) || n <= 0) return;
        int p = Mathf.Min(d.goal, Progress(id) + n);
        Prog[id] = p;
        PlayerPrefs.SetInt(PKey(id), p);
        if (p >= d.goal) Unlock(id);
        else PlayerPrefs.Save();
    }

    public static void ResetAll()
    {
        foreach (AchDef d in All)
        {
            PlayerPrefs.DeleteKey(UKey(d.id));
            PlayerPrefs.DeleteKey(PKey(d.id));
        }
        PlayerPrefs.DeleteKey("ach.hint");
        PlayerPrefs.Save();
        _loaded = false;
        Load();
    }
}

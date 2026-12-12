using System.Collections.Generic;
using UnityEngine;

public class Chip
{
    public string tag;
    public EvidenceState state;
}

public class CaseFile
{
    public static CaseFile Current;

    public Persona persona;
    public SuspectModel model;
    public List<FactDef> facts = new List<FactDef>();
    public List<Chip> chips = new List<Chip>();
    public List<RoundResult> results = new List<RoundResult>();

    public int timeMax, time;
    public float agitation = 5f, rapport = 40f, calibration = 100f;
    public bool shutdown, disclosed;
    public Note disclosedNote;

    public int questions, factAsks, reasks, verifies, calibs, pressures;

    public static CaseFile Create(Persona p, bool replicant, int day)
    {
        var c = new CaseFile { persona = p };
        foreach (FactDef f in p.facts) c.facts.Add(f.Clone());
        c.model = SuspectModel.Create(replicant, day);
        c.timeMax = c.time = Tuning.TimeBudget(day);

        FactDef err = null;
        if (Random.value < 0.5f)
        {
            err = c.facts[Random.Range(0, c.facts.Count)];
            err.official = err.wrong[err.wrong.Length - 1];
        }
        c.model.AssignLie(c.facts, err);
        Current = c;
        return c;
    }

    public int Spend(string tag)
    {
        int idx = chips.Count;
        chips.Add(new Chip { tag = tag, state = EvidenceState.Pending });
        time = Mathf.Max(0, time - 1);
        return idx;
    }

    public void SetChip(int idx, EvidenceState s)
    {
        if (idx >= 0 && idx < chips.Count) chips[idx].state = s;
    }

    public void Clamp()
    {
        agitation = Mathf.Clamp(agitation, 0f, 100f);
        rapport = Mathf.Clamp(rapport, 0f, 100f);
        calibration = Mathf.Clamp(calibration, 0f, 100f);
    }

    public FactDef Fact(string key)
    {
        foreach (FactDef f in facts) if (f.key == key) return f;
        return null;
    }

    private static int Num(string s)
    {
        int n;
        return int.TryParse(s, out n) ? n : -999;
    }

    public void Settle(bool correct)
    {
        GameState.ExtraLines.Clear();

        int good = 0, bad = 0;
        foreach (FactDef f in facts)
        {
            if (!f.flagged) continue;
            bool real = f.claims.Exists(cl => cl != f.truth && !(f.fuzzy && Mathf.Abs(Num(cl) - Num(f.truth)) <= 1));
            if (real) good++; else bad++;
        }

        int tools = 0;
        if (questions >= 3) tools++;
        if (factAsks >= 2) tools++;
        if (reasks >= 1) tools++;
        if (verifies >= 1) tools++;
        if (calibs >= 1) tools++;
        if (pressures >= 1) tools++;
        if (GameState.TapeAnalyzed) tools++;

        if (correct && good > 0) Achievements.Add("paper_trail", good);
        int confirmed = 0;
        foreach (RoundResult r in results) if (r.reading.confirmed) confirmed++;

        if (correct && good > 0)
            GameState.ExtraLines.Add(new ReportLine(Loc.T("Contradictions cited", "Найдены противоречия"), 15 * Mathf.Min(good, 3)));
        if (correct && confirmed > 0)
            GameState.ExtraLines.Add(new ReportLine(Loc.T("Tell confirmed", "Осечка подтверждена"), 15 * Mathf.Min(confirmed, 2)));
        if (bad > 0)
            GameState.ExtraLines.Add(new ReportLine(Loc.T("False accusations", "Ложные обвинения"), -15 * bad));
        if (correct && tools >= 5)
            GameState.ExtraLines.Add(new ReportLine(Loc.T("Thorough investigation", "Тщательное расследование"), 35));
        if (correct && time > 0)
            GameState.ExtraLines.Add(new ReportLine(Loc.T("Time saved", "Сэкономлено время"), Mathf.Min(12, 2 * time)));
        if (shutdown)
            GameState.ExtraLines.Add(new ReportLine(Loc.T("Procedure violation", "Нарушение процедуры"), -20));
        else if (agitation >= 85f)
            GameState.ExtraLines.Add(new ReportLine(Loc.T("Excessive pressure", "Чрезмерное давление"), -10));
    }
}

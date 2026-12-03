using System.Collections.Generic;
using UnityEngine;

public enum Stimulus { Neutral, Empathy, Fear, Memory, Moral }
public enum Anomaly { None, Lag, Flat, Misfire, Split, Dry }
public enum EvidenceState { Pending, Normal, Anomaly, Confirmed, Unreliable }
public enum Profile { Calm, Nervous, Stoic, Liar, Trauma, BetaBlock, Smooth, Glitchy, Mimic, Veteran }
public enum Note { None, Anxiety, BetaBlocker, Trauma }
public enum ActionKind { Question, Ask, Verify, Calibrate, Pressure, Verdict }

public static class Tuning
{
    public const float SlowLatency = 1.2f;
    public const float LagLatency = 1.5f;

    public static float ExpectedPulse(int i) { return i <= 0 ? 0f : (i == 1 ? 9f : 20f); }
    public static float ExpectedPupil(int i) { return i <= 0 ? 0f : (i == 1 ? 0.06f : 0.13f); }
    public static float ExpectedSkin(int i) { return i <= 0 ? 0f : (i == 1 ? 0.8f : 1.8f); }

    public static float ExpectedBreath(Stimulus t, int i)
    {
        if (i <= 0) return 0f;
        if (t == Stimulus.Fear) return i == 1 ? 3f : 6f;
        if (t == Stimulus.Moral) return i == 1 ? 1.5f : 3f;
        return i == 1 ? 0.5f : 1f;
    }

    public static int TimeBudget(int day) { return Mathf.Max(7, 11 - day); }
}

public class FactDef
{
    public string key, labelEn, labelRu, question, line, truth;
    public string[] wrong;
    public bool fuzzy;
    public string official, officialOriginal;
    public bool verified, flagged, locked;
    public List<string> claims = new List<string>();

    public string Label { get { return Loc.T(labelEn, labelRu); } }

    public FactDef(string key, string labelEn, string labelRu, string question, string line, string truth, bool fuzzy, params string[] wrong)
    {
        this.key = key;
        this.labelEn = labelEn;
        this.labelRu = labelRu;
        this.question = question;
        this.line = line;
        this.truth = truth;
        this.fuzzy = fuzzy;
        this.wrong = wrong;
        official = officialOriginal = truth;
    }

    public FactDef Clone()
    {
        return new FactDef(key, labelEn, labelRu, question, line, truth, fuzzy, wrong);
    }
}

public class QuestionDef
{
    public Stimulus type;
    public int intensity;
    public string text, humanAnswer, replicantAnswer, factKey;

    public bool IsFact { get { return factKey != null; } }

    public QuestionDef(Stimulus type, int intensity, string text, string humanAnswer, string replicantAnswer)
    {
        this.type = type;
        this.intensity = intensity;
        this.text = text;
        this.humanAnswer = humanAnswer;
        this.replicantAnswer = replicantAnswer;
    }
}

public class Persona
{
    public string key, label;
    public QuestionDef[] pool;
    public FactDef[] facts;
}

public class Reading
{
    public float expPulse, expPupil, expSkin, expBreath;
    public float pulse, pupil, skin, breath, latency, noise;
    public Anomaly anomaly, hidden, confirmedTell;
    public bool unreliable, precise, confirmed;

    public EvidenceState State
    {
        get
        {
            if (confirmed) return EvidenceState.Confirmed;
            if (unreliable) return EvidenceState.Unreliable;
            return anomaly != Anomaly.None ? EvidenceState.Anomaly : EvidenceState.Normal;
        }
    }

    public Anomaly TellToShow
    {
        get
        {
            if (confirmed) return confirmedTell;
            return unreliable ? Anomaly.None : anomaly;
        }
    }
}

public class RoundResult
{
    public int round;
    public QuestionDef question;
    public Reading reading;
}

public class SuspectModel
{
    public bool isReplicant;
    public Profile profile;
    public float basePulse, basePupil, baseSkin, baseBreath;
    public float jitterPulse = 3f, jitterPupil = 0.02f;
    public float reactPulse = 1f, reactPupil = 1f, reactSkin = 1f, reactBreath = 1f;
    public float stressDrift = 1f, tellChance, factDrift;
    public bool steadyBreath, fluent;
    public string lieKey;
    public float voiceSynth, voiceStress;
    public Note realNote, dossierNote;

    private float _skinFactor = 1f;
    private readonly Dictionary<string, string> _lies = new Dictionary<string, string>();

    private static Profile Pick(Profile[] p, float[] w)
    {
        float s = 0f;
        foreach (float x in w) s += x;
        float r = Random.value * s;
        for (int i = 0; i < p.Length; i++)
        {
            r -= w[i];
            if (r <= 0f) return p[i];
        }
        return p[p.Length - 1];
    }

    public static SuspectModel Create(bool replicant, int day)
    {
        var m = new SuspectModel { isReplicant = replicant };
        int d = day - 1;
        m.basePulse = Random.Range(66f, 80f);
        m.basePupil = Random.Range(0.46f, 0.54f);
        m.baseSkin = Random.Range(3.6f, 4.6f);
        m.baseBreath = Random.Range(13f, 16f);

        if (!replicant)
        {
            m.profile = Pick(
                new[] { Profile.Calm, Profile.Nervous, Profile.Stoic, Profile.Liar, Profile.Trauma, Profile.BetaBlock },
                new[] { 0.30f, 0.14f + 0.03f * d, 0.12f, 0.18f + 0.03f * d, 0.12f, 0.12f });
            m.voiceSynth = Random.Range(4f, 28f);
            m.voiceStress = Random.Range(8f, 28f);
            m.fluent = true;

            switch (m.profile)
            {
                case Profile.Nervous:
                    m.basePulse += 8f; m.basePupil += 0.03f; m.baseSkin += 1f;
                    m.reactPulse = m.reactPupil = m.reactSkin = m.reactBreath = 1.35f;
                    m.jitterPulse = 5f; m.jitterPupil = 0.035f;
                    m.realNote = Note.Anxiety;
                    m.voiceStress = Random.Range(45f, 70f);
                    break;
                case Profile.Stoic:
                    m.reactPulse = m.reactPupil = m.reactSkin = 0.30f;
                    m.reactBreath = 0.5f;
                    m.jitterPulse = 2f; m.jitterPupil = 0.012f;
                    m.voiceStress = Random.Range(5f, 25f);
                    break;
                case Profile.Liar:
                    m.voiceStress = Random.Range(65f, 92f);
                    break;
                case Profile.Trauma:
                    m.realNote = Note.Trauma;
                    m.voiceStress = Random.Range(30f, 55f);
                    break;
                case Profile.BetaBlock:
                    m.basePulse = Random.Range(52f, 61f);
                    m.reactPulse = 0.20f;
                    m.realNote = Note.BetaBlocker;
                    break;
            }
            float showChance = m.profile == Profile.BetaBlock ? 0.8f : 0.7f;
            m.dossierNote = (m.realNote != Note.None && Random.value < showChance) ? m.realNote : Note.None;
        }
        else
        {
            m.profile = Pick(
                new[] { Profile.Smooth, Profile.Glitchy, Profile.Mimic, Profile.Veteran },
                new[] { 0.25f, Mathf.Max(0.1f, 0.30f - 0.05f * d), 0.20f + 0.05f * d, 0.15f + 0.03f * d });
            m.voiceSynth = Random.Range(75f, 92f);
            m.voiceStress = Random.Range(5f, 30f);

            switch (m.profile)
            {
                case Profile.Smooth:
                    m.jitterPulse = 0.8f; m.jitterPupil = 0.005f;
                    m._skinFactor = Random.Range(0.05f, 0.2f);
                    m.steadyBreath = true; m.factDrift = 0.5f; m.tellChance = 0.25f; m.stressDrift = 0f;
                    break;
                case Profile.Glitchy:
                    m._skinFactor = Random.Range(0.05f, 0.25f);
                    m.steadyBreath = true; m.factDrift = 0.4f; m.tellChance = 0.5f; m.stressDrift = 0.35f;
                    if (Random.value < 0.2f) m.dossierNote = m.realNote = Note.BetaBlocker;
                    break;
                case Profile.Mimic:
                    m.jitterPulse = 2f; m.jitterPupil = 0.012f;
                    m._skinFactor = Random.Range(0.55f, 0.85f);
                    m.factDrift = 0.7f; m.tellChance = 0.10f; m.stressDrift = 1f; m.fluent = true;
                    m.voiceSynth = Random.Range(52f, 72f);
                    m.voiceStress = Random.Range(25f, 50f);
                    if (Random.value < 0.5f)
                        m.dossierNote = m.realNote = (Note)Random.Range(1, 4);
                    break;
                case Profile.Veteran:
                    m.jitterPulse = 1.5f; m.jitterPupil = 0.01f;
                    m._skinFactor = Random.Range(0.15f, 0.30f);
                    m.steadyBreath = true; m.factDrift = 0f; m.tellChance = 0.12f; m.stressDrift = 0f;
                    m.voiceSynth = Random.Range(82f, 96f);
                    m.voiceStress = Random.Range(5f, 25f);
                    break;
            }
        }
        return m;
    }

    public void AssignLie(List<FactDef> facts, FactDef exclude)
    {
        var options = new List<FactDef>();
        foreach (FactDef f in facts)
            if (!f.fuzzy && f != exclude) options.Add(f);
        if (options.Count > 0) lieKey = options[Random.Range(0, options.Count)].key;
    }

    public string Claim(FactDef f)
    {
        if (!isReplicant)
        {
            if (profile == Profile.Liar && f.key == lieKey)
            {
                string v;
                if (!_lies.TryGetValue(f.key, out v))
                {
                    v = f.wrong[Random.Range(0, f.wrong.Length)];
                    _lies[f.key] = v;
                }
                return v;
            }
            int n;
            if (f.fuzzy && Random.value < 0.25f && int.TryParse(f.truth, out n))
                return (n + (Random.value < 0.5f ? -1 : 1)).ToString();
            return f.truth;
        }

        if (Random.value < factDrift)
        {
            string last = f.claims.Count > 0 ? f.claims[f.claims.Count - 1] : null;
            string v = f.wrong[Random.Range(0, f.wrong.Length)];
            for (int i = 0; i < 8 && v == last; i++) v = f.wrong[Random.Range(0, f.wrong.Length)];
            return v;
        }
        return f.truth;
    }

    public Reading Roll(QuestionDef q, CaseFile c, bool precise)
    {
        int I = q.intensity;
        var r = new Reading
        {
            expPulse = Tuning.ExpectedPulse(I),
            expPupil = Tuning.ExpectedPupil(I),
            expSkin = Tuning.ExpectedSkin(I),
            expBreath = Tuning.ExpectedBreath(q.type, I),
            precise = precise,
            unreliable = c.calibration < 35f && !precise
        };

        if (!isReplicant) RollHuman(q, r, c);
        else RollReplicant(q, r, c);

        float nm = precise ? 0.3f : Mathf.Lerp(0.6f, 3.2f, 1f - c.calibration / 100f);
        if (r.unreliable) nm = 4f;
        r.noise = nm;
        r.pulse += Random.Range(-1.2f, 1.2f) * nm;
        r.pupil += Random.Range(-0.005f, 0.005f) * nm;
        r.skin += Random.Range(-0.12f, 0.12f) * nm;
        r.breath += Random.Range(-0.3f, 0.3f) * nm;

        r.anomaly = Classify(r, I);
        if (r.anomaly != Anomaly.None) r.hidden = Anomaly.None;
        if (r.unreliable) r.anomaly = Anomaly.None;
        return r;
    }

    private void RollHuman(QuestionDef q, Reading r, CaseFile c)
    {
        int I = q.intensity;
        float A = c.agitation / 100f;
        float amp = 1f + A * 0.5f;
        bool lie = q.IsFact && profile == Profile.Liar && q.factKey == lieKey;

        r.latency = Random.Range(0.35f, 0.85f) + 0.15f * I + Mathf.Max(0f, (60f - c.rapport) / 60f) * 0.45f;
        if (profile == Profile.Trauma && q.type == Stimulus.Memory && I >= 1)
            r.latency += Random.Range(1.0f, 1.8f);

        if (lie)
        {
            r.pulse = 11f * reactPulse * amp;
            r.pupil = 0.07f * reactPupil * amp;
            r.skin = Random.Range(1.5f, 2.1f) * reactSkin;
            r.breath = 1.5f * reactBreath;
            r.latency += Random.Range(0.5f, 1.0f);
            return;
        }

        if (I == 0)
        {
            r.pulse = Random.Range(-1f, 3f);
            r.pupil = Random.Range(0f, 0.02f);
            r.skin = Random.Range(0f, 0.15f);
            r.breath = Random.Range(-0.5f, 0.5f);
            if ((profile == Profile.Nervous && Random.value < 0.4f) || (A > 0.65f && Random.value < 0.5f))
            {
                r.pulse = Random.Range(9f, 13f);
                r.pupil = Random.Range(0.07f, 0.10f);
                r.skin = Random.Range(0.5f, 0.9f);
            }
            return;
        }

        float k = Random.Range(0.85f, 1.15f) * amp;
        r.pulse = r.expPulse * k * reactPulse;
        r.pupil = r.expPupil * k * reactPupil;
        r.skin = r.expSkin * k * reactSkin;
        r.breath = r.expBreath * k * reactBreath;

        float roll = Random.value;
        if (roll < 0.10f) r.latency = Mathf.Max(r.latency, Random.Range(1.2f, 1.4f));
        else if (roll < 0.17f && profile == Profile.Calm)
        {
            float cc = Random.Range(0.5f, 0.65f);
            r.pulse *= cc;
            r.pupil *= cc;
        }
    }

    private void RollReplicant(QuestionDef q, Reading r, CaseFile c)
    {
        int I = q.intensity;
        r.latency = Random.Range(0.5f, 0.95f) + 0.10f * I + Mathf.Max(0f, (60f - c.rapport) / 60f) * 0.45f;

        if (I == 0)
        {
            r.pulse = Random.Range(-1f, 2f);
            r.pupil = Random.Range(0f, 0.015f);
            r.skin = Random.Range(0f, 0.05f);
            r.breath = Random.Range(-0.3f, 0.3f);
        }
        else
        {
            float k = Random.Range(0.78f, 1.0f);
            r.pulse = r.expPulse * k;
            r.pupil = r.expPupil * k;
            r.skin = r.expSkin * k * _skinFactor;
            r.breath = steadyBreath ? Random.Range(0f, 0.8f) : r.expBreath * k;
        }

        if (Random.value >= tellChance) return;

        bool subtle = Random.value < 0.45f;
        Anomaly type;
        if (I == 0) type = Random.value < 0.6f ? Anomaly.Misfire : Anomaly.Lag;
        else
        {
            float p = Random.value;
            type = p < 0.40f ? Anomaly.Lag : (p < 0.75f ? Anomaly.Flat : Anomaly.Split);
        }

        switch (type)
        {
            case Anomaly.Lag:
                r.latency = subtle ? Random.Range(1.25f, 1.45f) : Random.Range(1.7f, 3.3f);
                break;
            case Anomaly.Flat:
                {
                    float cc = subtle ? Random.Range(0.42f, 0.58f) : Random.Range(0.05f, 0.25f);
                    r.pulse = r.expPulse * cc;
                    r.pupil = r.expPupil * cc;
                    break;
                }
            case Anomaly.Misfire:
                if (subtle) { r.pulse = Random.Range(5f, 7f); r.pupil = Random.Range(0.04f, 0.05f); }
                else { r.pulse = Random.Range(10f, 16f); r.pupil = Random.Range(0.07f, 0.11f); }
                break;
            case Anomaly.Split:
                {
                    float cc = subtle ? Random.Range(0.40f, 0.55f) : Random.Range(0.03f, 0.20f);
                    if (Random.value < 0.5f) r.pulse = r.expPulse * cc;
                    else r.pupil = r.expPupil * cc;
                    break;
                }
        }
        if (subtle) r.hidden = type;
    }

    public static Anomaly Classify(Reading r, int intensity)
    {
        if (r.latency >= Tuning.LagLatency) return Anomaly.Lag;
        if (intensity == 0)
            return (r.pulse >= 8f || r.pupil >= 0.06f) ? Anomaly.Misfire : Anomaly.None;

        float pr = r.pulse / r.expPulse;
        float ur = r.pupil / r.expPupil;
        float sr = r.skin / r.expSkin;
        if (pr < 0.35f && ur < 0.35f) return Anomaly.Flat;
        if ((pr >= 0.7f && ur <= 0.25f) || (ur >= 0.7f && pr <= 0.25f)) return Anomaly.Split;
        if (pr >= 0.6f && ur >= 0.6f && sr < 0.35f) return Anomaly.Dry;
        return Anomaly.None;
    }
}
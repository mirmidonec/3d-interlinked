using System.Collections.Generic;
using UnityEngine;

// ======================================================================
//  МОДЕЛЬ ДОПРОСА
//
//  Идея (одно правило, которое игрок учит за 1 минуту):
//    Каждый вопрос несёт эмоциональный заряд (NEUTRAL / MILD / STRONG).
//    Прибор показывает, что сделало бы ТЕЛО ЧЕЛОВЕКА в ответ на такой вопрос ("expected").
//    Человек реагирует БЫСТРО и СОРАЗМЕРНО заряду вопроса.
//    Репликант выдаёт одну из четырёх "осечек":
//      LAG      реакция тела приходит ПОЗДНО (долгая пауза перед ответом)
//      FLAT     реакция СЛИШКОМ СЛАБАЯ на заряженный вопрос
//      MISFIRE  сильная реакция на БЕЗОБИДНЫЙ вопрос
//      SPLIT    пульс и зрачок РАСХОДЯТСЯ (один реагирует, другой нет)
//    Две и более осечки за допрос = репликант вероятен.
//    Нервный человек может дать ложную осечку (красная сельдь), поэтому смотрим на ВСЕ раунды.
// ======================================================================

public enum Stimulus { Neutral, Empathy, Fear, Memory, Moral }

public enum Anomaly { None, Lag, Flat, Misfire, Split }

public enum EvidenceState { Pending, Normal, Anomaly, Confirmed, Unreliable }

public static class Tuning
{
    public const int Rounds = 5;

    public const float SlowLatency = 1.2f;   // выше: "медленно" (подсказка)
    public const float LagLatency = 1.5f;    // выше: LAG (осечка)

    public static float ExpectedPulse(int intensity)
    {
        return intensity <= 0 ? 0f : (intensity == 1 ? 9f : 20f);
    }

    public static float ExpectedPupil(int intensity)
    {
        return intensity <= 0 ? 0f : (intensity == 1 ? 0.06f : 0.13f);
    }
}

public class QuestionDef
{
    public Stimulus type;
    public int intensity;            // 0 нейтральный, 1 умеренный, 2 сильный
    public string text;
    public string humanAnswer;
    public string replicantAnswer;

    public QuestionDef(Stimulus type, int intensity, string text, string humanAnswer, string replicantAnswer)
    {
        this.type = type;
        this.intensity = intensity;
        this.text = text;
        this.humanAnswer = humanAnswer;
        this.replicantAnswer = replicantAnswer;
    }
}

/// <summary>Раунд: из pool случайно показываем show вопросов.</summary>
public class RoundDef
{
    public QuestionDef[] pool;
    public int show = 3;

    public RoundDef(int show, params QuestionDef[] pool)
    {
        this.show = show;
        this.pool = pool;
    }
}

public class Persona
{
    public string key;
    public string label;
    public RoundDef[] rounds;
}

/// <summary>Результат измерения на один ответ.</summary>
public class Reading
{
    public float expPulse, expPupil;      // что сделало бы тело человека
    public float pulse, pupil;            // пик реакции (дельта от базовой линии)
    public float latency;                 // пауза перед ответом, сек

    public Anomaly anomaly;               // осечка, которую прибор видит сам
    public Anomaly hidden;                // тонкая осечка: прибор молчит, её ловит только микровыражение
    public bool unreliable;               // сигнал "поплыл": флаги скрыты
    public bool precise;                  // калибровка удалась: шума нет
    public bool confirmed;                // игрок поймал микровыражение
    public Anomaly confirmedTell;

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

/// <summary>Физиология подозреваемого на сегодня: базовая линия, характер, план осечек.</summary>
public class SuspectModel
{
    public bool isReplicant;
    public bool nervous;      // человек: тревожный (завышенные показатели, ложные осечки на пустых вопросах)
    public bool smooth;       // репликант: подозрительно ровный пульс

    public float basePulse, basePupil;
    public float jitterPulse, jitterPupil;
    public float reactivity = 1f;

    private bool[] _tellRound;

    public static SuspectModel Create(bool replicant, int day, int rounds)
    {
        var m = new SuspectModel { isReplicant = replicant };
        m.reactivity = Random.Range(0.92f, 1.08f);

        if (!replicant)
        {
            float pNervous = Mathf.Clamp(0.25f + 0.10f * (day - 1), 0.25f, 0.60f);
            m.nervous = Random.value < pNervous;
            m.basePulse = Random.Range(66f, 80f) + (m.nervous ? 8f : 0f);
            m.basePupil = Random.Range(0.46f, 0.54f) + (m.nervous ? 0.03f : 0f);
            m.jitterPulse = m.nervous ? 5f : 3f;
            m.jitterPupil = m.nervous ? 0.035f : 0.02f;
            if (m.nervous) m.reactivity *= 1.35f;
        }
        else
        {
            m.smooth = Random.value < 0.55f;
            m.basePulse = Random.Range(64f, 78f);
            m.basePupil = Random.Range(0.46f, 0.54f);
            m.jitterPulse = m.smooth ? 0.8f : 3f;
            m.jitterPupil = m.smooth ? 0.005f : 0.02f;

            // В каких раундах репликант "сорвётся". Раунд 1 (базовая линия) всегда чист.
            int tells = day <= 3 ? 3 : 2;
            tells = Mathf.Min(tells, rounds - 1);
            m._tellRound = new bool[rounds];
            var idx = new List<int>();
            for (int i = 1; i < rounds; i++) idx.Add(i);
            for (int i = 0; i < tells; i++)
            {
                int pick = Random.Range(0, idx.Count);
                m._tellRound[idx[pick]] = true;
                idx.RemoveAt(pick);
            }
        }
        return m;
    }

    public Reading Roll(QuestionDef q, int round, bool unreliable, bool precise)
    {
        int I = q.intensity;
        var r = new Reading
        {
            expPulse = Tuning.ExpectedPulse(I),
            expPupil = Tuning.ExpectedPupil(I),
            unreliable = unreliable,
            precise = precise
        };

        if (!isReplicant) RollHuman(q, r);
        else RollReplicant(q, round, r);

        // шум измерения
        if (unreliable)
        {
            r.pulse += Random.Range(-8f, 8f);
            r.pupil += Random.Range(-0.05f, 0.05f);
        }
        else if (!precise)
        {
            r.pulse += Random.Range(-1.5f, 1.5f);
            r.pupil += Random.Range(-0.006f, 0.006f);
        }

        r.anomaly = Classify(r, I);
        if (r.anomaly != Anomaly.None) r.hidden = Anomaly.None;
        if (unreliable) r.anomaly = Anomaly.None;   // флаги скрыты, но hidden остаётся для микровыражения
        return r;
    }

    // ------------------------------------------------------------------
    // Человек: быстро и соразмерно. Редкие "человеческие" странности.
    // ------------------------------------------------------------------
    private void RollHuman(QuestionDef q, Reading r)
    {
        int I = q.intensity;
        r.latency = Random.Range(0.35f, 0.85f) + 0.15f * I;

        if (I == 0)
        {
            r.pulse = Random.Range(-1f, 3f);
            r.pupil = Random.Range(0f, 0.02f);
            // тревожный человек вздрагивает на пустом вопросе: ложная "осечка"
            if (nervous && Random.value < 0.55f)
            {
                r.pulse = Random.Range(9f, 13f);
                r.pupil = Random.Range(0.07f, 0.10f);
            }
            return;
        }

        float k = reactivity * Random.Range(0.85f, 1.15f);
        r.pulse = r.expPulse * k;
        r.pupil = r.expPupil * k;

        float roll = Random.value;
        if (roll < 0.12f)
        {
            r.latency = Random.Range(1.2f, 1.4f);            // замялся (подсказка "SLOW", но не осечка)
        }
        else if (roll < 0.20f)
        {
            float c = Random.Range(0.5f, 0.65f);              // собранный человек: реакция слабее (подсказка "LOW")
            r.pulse = r.expPulse * c;
            r.pupil = r.expPupil * c;
        }
        else if (!nervous && roll < 0.25f)
        {
            float c = Random.Range(0.10f, 0.30f);             // стоик: редкая ложная FLAT
            r.pulse = r.expPulse * c;
            r.pupil = r.expPupil * c;
        }
    }

    // ------------------------------------------------------------------
    // Репликант: либо "убедительно проходит", либо срывается (план по раундам).
    // ------------------------------------------------------------------
    private void RollReplicant(QuestionDef q, int round, Reading r)
    {
        int I = q.intensity;

        // убедительная имитация
        r.latency = Random.Range(0.5f, 0.95f) + 0.10f * I;
        if (I == 0)
        {
            r.pulse = Random.Range(-1f, 2f);
            r.pupil = Random.Range(0f, 0.015f);
        }
        else
        {
            float k = Random.Range(0.75f, 1.0f);
            r.pulse = r.expPulse * k;
            r.pupil = r.expPupil * k;
        }

        bool tell = _tellRound != null && round < _tellRound.Length && _tellRound[round];
        if (!tell) return;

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
                    float c = subtle ? Random.Range(0.42f, 0.58f) : Random.Range(0.05f, 0.25f);
                    r.pulse = r.expPulse * c;
                    r.pupil = r.expPupil * c;
                    break;
                }

            case Anomaly.Misfire:
                if (subtle) { r.pulse = Random.Range(5f, 7f); r.pupil = Random.Range(0.04f, 0.05f); }
                else { r.pulse = Random.Range(10f, 16f); r.pupil = Random.Range(0.07f, 0.11f); }
                break;

            case Anomaly.Split:
                {
                    float c = subtle ? Random.Range(0.40f, 0.55f) : Random.Range(0.03f, 0.20f);
                    if (Random.value < 0.5f) r.pulse = r.expPulse * c;
                    else r.pupil = r.expPupil * c;
                    break;
                }
        }

        if (subtle) r.hidden = type;
    }

    // ------------------------------------------------------------------
    // Единственное место, где решается, что прибор считает осечкой.
    // ------------------------------------------------------------------
    public static Anomaly Classify(Reading r, int intensity)
    {
        if (r.latency >= Tuning.LagLatency) return Anomaly.Lag;

        if (intensity == 0)
            return (r.pulse >= 8f || r.pupil >= 0.06f) ? Anomaly.Misfire : Anomaly.None;

        float pr = r.pulse / r.expPulse;
        float ur = r.pupil / r.expPupil;
        if (pr < 0.35f && ur < 0.35f) return Anomaly.Flat;
        if ((pr >= 0.7f && ur <= 0.25f) || (ur >= 0.7f && pr <= 0.25f)) return Anomaly.Split;
        return Anomaly.None;
    }
}

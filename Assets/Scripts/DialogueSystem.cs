using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering.PostProcessing;

public class DialogueSystem : MonoBehaviour
{
    public static DialogueSystem instance;

    public TMP_Text dialogueText;
    public Button[] questionButtons;
    public TMP_Text pulseText;
    public TMP_Text pupilText;
    public TMP_Text delayText;
    public GameObject QuestionPanel;
    public GameObject AnswerPanel;
    public GameObject FinalChoicePanel;
    public GameObject statsPanel;
    public Button replicantButton;
    public Button humanButton;
    public Button tapeButton;
    public TMP_Text finalStatsText;
    public EyeBehaviour eyeBehaviour;

    public float typingSpeed = 0.04f;
    public AudioClip type;
    public AudioClip buttonChooseSound;
    public AudioSource source;
    public AudioSource Ost;
    public AudioClip rain;
    public AudioClip endClip;

    public PostProcessVolume volume;
    public CameraTranzition tranz;

    public bool IsDone;
    public bool isFinaleStart;
    public bool iScHOICErEPLICANT;

    [HideInInspector] public InterrogationUI ui;

    private Persona _persona;
    private CaseFile _case;
    private readonly HashSet<QuestionDef> _asked = new HashSet<QuestionDef>();
    private readonly Dictionary<string, QuestionDef> _factQs = new Dictionary<string, QuestionDef>();
    private QuestionDef[] _turnQs;
    private int _turn, _drifts;
    private bool _preciseNext, _guardDown, _baseSet, _ending;
    private bool _voiceSpent;

    private bool isTyping;
    private bool isWaitingForClick;

    private float _reactStart = -99f;
    private float _peakPulse, _peakPupil, _peakSkin, _peakBreath;
    private float _delay, _noiseUntil, _seed;
    private float _livePulse, _livePupil, _liveSkin, _liveBreath;

    private Vignette vignette;

    private static readonly Color Green = new Color(0.431f, 0.561f, 0.306f);
    private static readonly Color Amber = new Color(0.788f, 0.557f, 0.165f);
    private static readonly Color Red = new Color(0.557f, 0.29f, 0.224f);

    private void Awake()
    {
        instance = this;
        ui = GetComponent<InterrogationUI>();
        if (ui == null) ui = gameObject.AddComponent<InterrogationUI>();
        ui.Bind(this);
    }

    private void Start()
    {
        

       _persona = InterrogationContent.ForIndex(GameState.TodayPersona);
        _case = CaseFile.Create(_persona, GameState.SuspectIsReplicant, GameState.Day);
        _seed = Random.value * 100f;

        foreach (FactDef f in _case.facts)
            _factQs[f.key] = InterrogationContent.FactQuestion(f);

        ui.SetCase(_case);
        AnswerPanel.SetActive(false);
        OpenMenu();
    }

    private void Update()
    {
        UpdatePhysiology();

        if (Input.GetMouseButtonDown(0) && !(ui != null && ui.ConsumesClick))
        {
            if (isTyping) isTyping = false;
            else if (isWaitingForClick) isWaitingForClick = false;
        }
    }

    private void UpdatePhysiology()
    {
        if (_case == null) return;
        SuspectModel m = _case.model;

        float t = Time.time;
        float rt = t - _reactStart;
        float excP = 0f, excU = 0f, excS = 0f, excB = 0f;
        if (rt >= 0f)
        {
            excP = _peakPulse * 1.27f * (1f - Mathf.Exp(-rt / 0.35f)) * Mathf.Exp(-rt / 5.5f);
            excU = _peakPupil * 1.27f * (1f - Mathf.Exp(-rt / 0.25f)) * Mathf.Exp(-rt / 4.0f);
            excS = _peakSkin * 1.4f * (1f - Mathf.Exp(-rt / 0.9f)) * Mathf.Exp(-rt / 8f);
            excB = _peakBreath * 1.4f * (1f - Mathf.Exp(-rt / 0.8f)) * Mathf.Exp(-rt / 6f);
        }

        float drift = _case.agitation / 100f * m.stressDrift;
        float jp = (Mathf.PerlinNoise(t * 0.7f, _seed) - 0.5f) * 2f * m.jitterPulse;
        float ju = (Mathf.PerlinNoise(t * 0.9f, _seed + 5f) - 0.5f) * 2f * m.jitterPupil;
        float js = (Mathf.PerlinNoise(t * 0.5f, _seed + 7f) - 0.5f) * 0.3f;
        float jb = (Mathf.PerlinNoise(t * 0.4f, _seed + 11f) - 0.5f) * (m.steadyBreath ? 0.1f : 1.2f);

        bool unrel = t < _noiseUntil || _case.calibration < Tuning.UnreliableBelow;
        float nm = Mathf.Lerp(0.3f, 1.6f, 1f - _case.calibration / 100f);
        float np = unrel ? (Mathf.PerlinNoise(t * 5f, _seed + 9f) - 0.5f) * 14f : 0f;
        float nu = unrel ? (Mathf.PerlinNoise(t * 4f, _seed + 13f) - 0.5f) * 0.10f : 0f;
        float cn = (Mathf.PerlinNoise(t * 3f, _seed + 21f) - 0.5f) * 2f * nm;

        _livePulse = m.basePulse + drift * 18f + excP + jp + np + cn;
        _livePupil = Mathf.Clamp01(m.basePupil + drift * 0.05f + excU + ju + nu + cn * 0.004f);
        _liveSkin = m.baseSkin + drift * 2.5f + excS + js + cn * 0.1f;
        _liveBreath = m.baseBreath + drift * 4f + excB + jb;

        if (eyeBehaviour != null) eyeBehaviour.SetPupilTarget(_livePupil);
        if (ui != null)
        {
            ui.SetStats(_livePulse, _livePupil, _delay, _liveSkin, _liveBreath);
            ui.SetSignalUnreliable(unrel);
        }
    }

    private void TriggerReaction(Reading rd)
    {
        _reactStart = Time.time;
        _peakPulse = rd.pulse;
        _peakPupil = rd.pupil;
        _peakSkin = rd.skin;
        _peakBreath = rd.breath;
    }

    private float DriftChance()
    {
        return 0.18f + 0.05f * (GameState.Day - 1);
    }

    private void OpenMenu()
    {
        if (_ending) return;
        if (_case.shutdown || _case.time <= 0)
        {
            StartCoroutine(EndRoutine());
            return;
        }

        if (_turn >= 2 && _drifts < 2 && Random.value < DriftChance())
        {
            _drifts++;
            _case.calibration = Mathf.Max(0f, _case.calibration - 30f);
            _noiseUntil = Time.time + 6f;
            ui.Banner(Loc.T("SIGNAL DRIFT: calibration dropped", "ПОМЕХИ: калибровка сбита"), Amber);
        }

        if (_case.time == 1 && GameState.TapeLoaded && !_voiceSpent)
            ui.Banner(Loc.T("LAST TIME UNIT: keep it for voice analysis", "ПОСЛЕДНЯЯ ЕДИНИЦА ВРЕМЕНИ: оставьте на анализ голоса"), Amber);

        _delay = 0f;
        ui.SetExpected(null);
        dialogueText.text = "";
        AnswerPanel.SetActive(false);
        QuestionPanel.SetActive(true);
        _turnQs = InterrogationContent.PickTurn(_persona.pool, _asked, _turn == 0);
        _turn++;
        ui.ShowMenu(_turnQs, OnAction);
    }

    private void OnAction(ActionKind kind, int index)
    {
        if (source != null && buttonChooseSound != null) source.PlayOneShot(buttonChooseSound);
        ui.LockMenu();
        switch (kind)
        {
            case ActionKind.Question:
                _asked.Add(_turnQs[index]);
                _case.questions++;
                StartCoroutine(AskRoutine(_turnQs[index], null));
                break;
            case ActionKind.Ask:
                FactDef f = _case.facts[index];
                if (f.claims.Count > 0) _case.reasks++; else _case.factAsks++;
                StartCoroutine(AskRoutine(_factQs[f.key], f));
                break;
            case ActionKind.Verify:
                StartCoroutine(VerifyRoutine(_case.facts[index]));
                break;
            case ActionKind.Calibrate:
                StartCoroutine(CalibrateRoutine());
                break;
            case ActionKind.Pressure:
                StartCoroutine(PressureRoutine());
                break;
            case ActionKind.Verdict:
                StartCoroutine(ShowFinalResult());
                break;
        }
    }

    private void ApplyEffects(QuestionDef q)
    {
        float a = q.intensity == 2 ? 18f : (q.intensity == 1 ? 9f : 0f);
        if (q.type == Stimulus.Empathy)
        {
            _case.rapport += q.intensity == 2 ? 16f : 10f;
            _case.agitation -= 8f;
        }
        else if (q.type == Stimulus.Fear || q.type == Stimulus.Moral)
        {
            _case.agitation += a;
            _case.rapport -= q.intensity * 4f;
        }
        else if (q.type == Stimulus.Memory)
        {
            _case.agitation += a * 0.6f;
            _case.rapport += 1f;
        }
        else if (q.IsFact) _case.rapport -= 1f;
        else
        {
            _case.agitation -= 6f;
            _case.rapport += 4f;
        }
        _case.Clamp();
    }

    private IEnumerator AskRoutine(QuestionDef q, FactDef fact)
    {
        int chip = _case.Spend(q.IsFact ? "ASK" : "Q");
        QuestionPanel.SetActive(false);
        AnswerPanel.SetActive(true);
        dialogueText.text = "";

        if (!_baseSet)
        {
            _baseSet = true;
            ui.SetBaseline(_livePulse, _livePupil, _liveSkin, _liveBreath);
        }

        ApplyEffects(q);
        bool precise = _preciseNext || _guardDown;
        Reading rd = _case.model.Roll(q, _case, precise);
        if (_guardDown && rd.hidden != Anomaly.None && !rd.unreliable)
        {
            rd.anomaly = rd.hidden;
            rd.hidden = Anomaly.None;
        }
        _preciseNext = false;
        _guardDown = false;
        _case.calibration = Mathf.Max(0f, _case.calibration - (q.intensity == 0 ? Random.Range(5f, 8f) : Random.Range(14f, 20f)));

        ui.SetExpected(q);

        yield return TypeLine(q.text, InterrogationUI.Detective, true);
        if (DialogueLog.Instance != null) DialogueLog.Instance.AddDetectiveMessage(q.text);

        ui.SetSpeaker(InterrogationUI.Suspect);
        float waited = 0f;
        int lastDots = -1;
        while (waited < rd.latency)
        {
            int dots = ((int)(waited / 0.35f) % 3) + 1;
            if (dots != lastDots)
            {
                dialogueText.text = new string('.', dots);
                lastDots = dots;
            }
            _delay = waited;
            waited += Time.deltaTime;
            yield return null;
        }
        _delay = rd.latency;

        TriggerReaction(rd);
        if (rd.unreliable) _noiseUntil = Time.time + 9f;

        string answer;
        if (fact != null)
        {
            string claim = _case.model.Claim(fact);
            fact.claims.Add(claim);
            bool fluent = _case.model.fluent || !_case.model.isReplicant;
            answer = fluent ? string.Format(fact.line, claim) : claim + ".";
        }
        else answer = _case.model.isReplicant ? q.replicantAnswer : q.humanAnswer;

        yield return TypeLine(answer, InterrogationUI.Suspect, false);
        if (DialogueLog.Instance != null) DialogueLog.Instance.AddSuspectMessage(answer);

        DBdata.Questions.Add(new QuestionData
        {
            questionText = q.text,
            answer = new AnswerData
            {
                answerText = answer,
                effect = new DialogueEffect { pupilChange = rd.pupil, delayChange = rd.latency, pulseChange = rd.pulse }
            }
        });

        _case.results.Add(new RoundResult { round = chip, question = q, reading = rd });
        _case.SetChip(chip, rd.State);
        ui.ShowReading(chip, q, rd);

        MaybeSpawnMicro(chip, q, rd);

        yield return WaitForClick();
        ui.HideMicro();
        yield return AfterAction();
    }

    private void MaybeSpawnMicro(int chip, QuestionDef q, Reading rd)
    {
        bool real = rd.genuine && rd.anomaly != Anomaly.None;
        float chance = real ? 0.7f : (rd.anomaly != Anomaly.None ? 0.6f : 0.3f);
        if (Random.value > chance) return;

        ui.ShowMicro(2.2f, clicked =>
        {
            if (!clicked) return;

            if (real && !rd.confirmed)
            {
                rd.confirmed = true;
                Achievements.Add("sharp_eye");
                rd.confirmedTell = rd.anomaly;
                ui.FloatText(Loc.T("TELL CAPTURED: ", "ОСЕЧКА ПОЙМАНА: ") + InterrogationUI.AnomalyName(rd.confirmedTell), Red);
                _case.SetChip(chip, EvidenceState.Confirmed);
                ui.ShowReading(chip, q, rd);
            }
            else
            {
                _case.agitation += 12f;
                _case.rapport -= 12f;
                _case.calibration -= 12f;
                _case.Clamp();
                ui.FloatText(Loc.T("NOTHING FOUND: suspect irritated", "НИЧЕГО НЕ НАЙДЕНО: подозреваемый раздражён"), new Color(0.788f, 0.765f, 0.647f));
            }
        });
    }

    private IEnumerator VerifyRoutine(FactDef f)
    {
        int chip = _case.Spend("VER");
        _case.verifies++;
        QuestionPanel.SetActive(false);
        bool ok = false;
        yield return ui.RunArchive(4, 1.4f, 5f, r => ok = r);

        if (ok)
        {
            f.verified = true;
            Achievements.Add("record_keeper");
            f.official = f.truth;
            _case.SetChip(chip, EvidenceState.Normal);
            ui.Banner(Loc.T("RECORD VERIFIED: ", "ЗАПИСЬ ПОДТВЕРЖДЕНА: ") + f.Label, Green);
        }
        else
        {
            f.locked = true;
            if (_case.time > 0) _case.Spend("X");
            _case.SetChip(chip, EvidenceState.Unreliable);
            ui.Banner(Loc.T("ARCHIVE LOCKED: extra time lost", "АРХИВ ЗАБЛОКИРОВАН: потеряно время"), Red);
        }
        yield return new WaitForSeconds(1.2f);
        yield return AfterAction();
    }

    private IEnumerator CalibrateRoutine()
    {
        int chip = _case.Spend("CAL");
        _case.calibs++;
        QuestionPanel.SetActive(false);
        int hits = 0;
        yield return ui.RunCalibration(6, Mathf.Max(0.85f, 1.5f - 0.15f * (GameState.Day - 1)), h => hits = h);

        if (hits >= 5)
        {
            _case.calibration = 100f;
            _preciseNext = true;
            _case.SetChip(chip, EvidenceState.Normal);
            ui.Banner(Loc.T("CALIBRATED: the next reading is exact", "КАЛИБРОВКА: следующее измерение точное"), Green);
        }
        else if (hits >= 3)
        {
            _case.calibration = Mathf.Min(100f, _case.calibration + 45f);
            _case.SetChip(chip, EvidenceState.Normal);
            ui.Banner(Loc.T("Signal stabilized", "Сигнал стабилизирован"), Amber);
        }
        else
        {
            _case.calibration = Mathf.Max(0f, _case.calibration - 15f);
            _noiseUntil = Time.time + 6f;
            _case.SetChip(chip, EvidenceState.Unreliable);
            ui.Banner(Loc.T("CALIBRATION FAILED: signal degraded", "КАЛИБРОВКА ПРОВАЛЕНА: сигнал хуже"), Red);
        }
        yield return new WaitForSeconds(1.2f);
        yield return AfterAction();
    }

    private IEnumerator PressureRoutine()
    {
        int chip = _case.Spend("PRS");
        _case.pressures++;
        QuestionPanel.SetActive(false);
        float frac = 0f;
        yield return ui.RunPressure(5f, f => frac = f);

        if (frac >= 0.6f)
        {
            _guardDown = true;
            _case.agitation += 12f;
            _case.calibration -= 8f;
            _case.SetChip(chip, EvidenceState.Normal);
            ui.Banner(Loc.T("GUARD DOWN: next reading is exact and exposes hidden tells", "ЗАЩИТА ПРОБИТА: следующее измерение точное и вскроет скрытые осечки"), Green);
        }
        else
        {
            _case.agitation += 25f;
            _case.rapport -= 15f;
            _case.calibration -= 10f;
            _case.SetChip(chip, EvidenceState.Unreliable);
            ui.Banner(Loc.T("SUSPECT RESISTS: agitation up, trust down", "ПОДОЗРЕВАЕМЫЙ СОПРОТИВЛЯЕТСЯ: агитация выше, доверие ниже"), Red);
        }
        _case.Clamp();
        yield return new WaitForSeconds(1.2f);
        yield return AfterAction();
    }

    private IEnumerator AfterAction()
    {
        _case.agitation -= 2f;
        _case.Clamp();
        if (_case.agitation >= 99.5f) { _case.shutdown = true; Achievements.Unlock("gone_quiet"); }

        if (!_case.disclosed && _case.rapport >= 60f && !_case.shutdown)
        {
            _case.disclosed = true;
            _case.disclosedNote = _case.model.realNote;
            ui.Banner(Loc.T("SUBJECT OPENS UP: medical note disclosed", "ПОДОЗРЕВАЕМЫЙ ОТКРЫЛСЯ: раскрыта медицинская заметка"), Green);
            yield return new WaitForSeconds(1.2f);
        }
        OpenMenu();
    }

    private IEnumerator EndRoutine()
    {
        _ending = true;
        QuestionPanel.SetActive(false);
        if (_case.shutdown)
            ui.Banner(Loc.T("SUBJECT SHUTS DOWN: interrogation over", "ПОДОЗРЕВАЕМЫЙ ЗАМКНУЛСЯ: допрос окончен"), Red);
        else
            ui.Banner(Loc.T("TIME IS UP: give your verdict", "ВРЕМЯ ВЫШЛО: вынесите вердикт"), Amber);
        yield return new WaitForSeconds(2f);
        yield return ShowFinalResult();
    }

    private IEnumerator TypeLine(string fullText, int speaker, bool wait)
    {
        ui.SetSpeaker(speaker);
        isTyping = true;
        dialogueText.text = "";

        for (int i = 0; i < fullText.Length; i++)
        {
            if (!isTyping)
            {
                dialogueText.text = fullText;
                break;
            }

            dialogueText.text += fullText[i];
            if (type != null && source != null)
            {
                source.pitch = Random.Range(0.9f, 1.1f);
                source.PlayOneShot(type);
            }

            yield return new WaitForSeconds(typingSpeed);
        }

        isTyping = false;
        if (wait) yield return WaitForClick();
    }

    private IEnumerator WaitForClick()
    {
        isWaitingForClick = true;
        if (ui != null) ui.SetWaiting(true);

        yield return new WaitForEndOfFrame();
        yield return new WaitUntil(() => !isWaitingForClick);

        if (ui != null) ui.SetWaiting(false);
    }

    private IEnumerator ShowFinalResult()
    {
        _ending = true;
        QuestManager.Instance.CompleteStep(2);
        QuestionPanel.SetActive(false);
        statsPanel.SetActive(false);
        FinalChoicePanel.SetActive(false);
        AnswerPanel.SetActive(false);
        dialogueText.text = "";
        if (finalStatsText != null) finalStatsText.text = "";

        StartCoroutine(FinalAmbience());

        string endLine = Loc.T("The interrogation is over...", "Допрос окончен...");
        string verdictLine = Loc.T("What is your final verdict?", "Каков твой окончательный вердикт?");

        yield return new WaitForSeconds(0.4f);
        AnswerPanel.SetActive(true);
        yield return TypeLine(endLine, -1, true);
        yield return new WaitForSeconds(0.3f);

        ui.SetEvidenceSummary(_case);

        yield return new WaitForSeconds(0.3f);
        yield return TypeLine(verdictLine, -1, true);

        FinalChoicePanel.SetActive(true);
        if (tapeButton != null)
        {
            tapeButton.gameObject.SetActive(GameState.TapeLoaded);
            tapeButton.interactable = _voiceSpent || _case.time >= 1;
            tapeButton.onClick.RemoveAllListeners();
            tapeButton.onClick.AddListener(EbalsaGryzno);
        }
        AnswerPanel.SetActive(false);

        replicantButton.onClick.RemoveAllListeners();
        humanButton.onClick.RemoveAllListeners();
        isFinaleStart = true;
        replicantButton.onClick.AddListener(() => OnFinalChoice(true));
        humanButton.onClick.AddListener(() => OnFinalChoice(false));
    }

    private IEnumerator FinalAmbience()
    {
        if (Ost == null) yield break;

        Ost.volume = 0f;
        Ost.clip = endClip;
        Ost.Play();

        float duration = 6f;
        float timer = 0f;
        float targetVolume = 0.4f;
        float targetVolumeVin = 0.7f;

        if (volume != null)
            volume.profile.TryGetSettings(out vignette);

        while (timer < duration)
        {
            timer += Time.deltaTime;
            Ost.volume = Mathf.Lerp(0f, targetVolume, timer / duration);
            if (vignette != null)
                vignette.intensity.value = Mathf.Lerp(0f, targetVolumeVin, timer / duration);
            yield return null;
        }
        Ost.volume = targetVolume;
    }

    public void EbalsaGryzno()
    {
        if (!_voiceSpent && _case.time < 1) return;
        if (!_voiceSpent) { _voiceSpent = true; _case.Spend("VOX"); }
        if (PcScreenSwitcher.Instance != null) PcScreenSwitcher.Instance.RequestVoice();
        FinalChoicePanel.SetActive(false);
        StartCoroutine(tranz.TransitionToTarget());
    }

    private void OnFinalChoice(bool isReplicant)
    {
        iScHOICErEPLICANT = isReplicant;
        GameState.RecordVerdict(isReplicant, GameState.SuspectIsReplicant);
        _case.Settle(GameState.SuspectIsReplicant == isReplicant);
        if (tapeButton != null) tapeButton.gameObject.SetActive(false);
        FinalChoicePanel.SetActive(false);
        AnswerPanel.SetActive(true);

        DBdata.CurrentSessionResults.Add(new SessionResult
        {
            IsReplicant = isReplicant,
            IsCorrect = GameState.SuspectIsReplicant == isReplicant
        });

        if (isReplicant)
        {
            QuestManager.Instance.CompleteStep(3);
            QuestManager.Instance.Init(2);
            CameraEffectManager.Instance.StartRed();
        }
        else
        {
            QuestManager.Instance.CompleteStep(3);
            QuestManager.Instance.Init(3);
            if (Ost != null && rain != null) { Ost.clip = rain; Ost.Play(); }
            if (vignette != null) vignette.intensity.value = 0f;
        }

        IsDone = true;
        isFinaleStart = false;
        NpcChoiser.Instance.currentNpc.CloseDialogue();
        if (isReplicant && GameState.Ammo <= 0)
        {
            if (GameState.SuspectIsReplicant)
                NpcChoiser.Instance.currentNpc.BeginAttack(Loc.T("You had no bullets. The replicant killed you.", "У вас не было патронов. Репликант убил вас."));
            else if (DayUI.Instance != null)
                DayUI.Instance.FinishDay(2f);
        }
    }
}

[System.Serializable]
public class QuestionData
{
    public string questionText;
    public AnswerData answer;
}

[System.Serializable]
public class AnswerData
{
    public string answerText;
    public DialogueEffect effect;
}

[System.Serializable]
public class DialogueEffect
{
    public float pupilChange;
    public float delayChange;
    public float pulseChange;
}
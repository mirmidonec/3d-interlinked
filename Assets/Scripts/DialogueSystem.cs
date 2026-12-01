using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering.PostProcessing;

/// <summary>
/// Режиссёр допроса. Вся "наука" в InterrogationModel, весь контент в InterrogationContent,
/// вся картинка в InterrogationUI. Здесь только порядок событий:
///
///   5 раундов -> (иногда помехи сигнала) -> выбор вопроса -> пауза -> реакция тела -> ответ
///   -> карточка измерения (+ иногда микровыражение, которое можно поймать кликом)
///   -> финал: вердикт.
/// </summary>
public class DialogueSystem : MonoBehaviour
{
    public static DialogueSystem instance;

    [Header("UI (подменяет InterrogationUI, старые ссылки нужны, чтобы спрятать старый интерфейс)")]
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
    public Button tapeButton;          // "Прослушать запись"
    public TMP_Text finalStatsText;
    public EyeBehaviour eyeBehaviour;

    [Header("Звук")]
    public float typingSpeed = 0.04f;
    public AudioClip type;
    public AudioClip buttonChooseSound;
    public AudioSource source;
    public AudioSource Ost;
    public AudioClip rain;
    public AudioClip endClip;

    [Header("Финал")]
    public PostProcessVolume volume;
    public CameraTranzition tranz;

    public bool IsDone;
    public bool isFinaleStart;
    public bool iScHOICErEPLICANT;

    [HideInInspector] public InterrogationUI ui;

    private Persona _persona;
    private SuspectModel _model;
    private readonly List<QuestionDef[]> _roundQuestions = new List<QuestionDef[]>();
    private readonly List<RoundResult> _results = new List<RoundResult>();
    private int _round;
    private int _drifts;
    private bool _unreliableNext, _preciseNext;

    private bool isTyping;
    private bool isWaitingForClick;

    // физиология на экране
    private float _reactStart = -99f;
    private float _peakPulse, _peakPupil;
    private float _delay;
    private float _noiseUntil;
    private float _seed;

    private Vignette vignette;

    private static readonly Color Green = new Color(0.49f, 0.99f, 0.60f);
    private static readonly Color Amber = new Color(1f, 0.78f, 0.34f);
    private static readonly Color Red = new Color(1f, 0.42f, 0.42f);

    // ===================================================================
    // Старт
    // ===================================================================

    private void Awake()
    {
        instance = this;
        ui = GetComponent<InterrogationUI>();
        if (ui == null) ui = gameObject.AddComponent<InterrogationUI>();
        ui.Bind(this);
    }

    private void Start()
    {
        string npcName = (NpcChoiser.Instance != null && NpcChoiser.Instance.currentNpc != null)
            ? NpcChoiser.Instance.currentNpc.gameObject.name
            : "";

        _persona = InterrogationContent.ForNpc(npcName);
        _model = SuspectModel.Create(GameState.SuspectIsReplicant, GameState.Day, _persona.rounds.Length);
        _seed = Random.value * 100f;

        for (int i = 0; i < _persona.rounds.Length; i++)
            _roundQuestions.Add(InterrogationContent.PickRound(_persona.rounds[i], i == 0));

        ui.SetBaseline(_model.basePulse, _model.basePupil);
        ui.SetCaseInfo(_persona.label, _roundQuestions.Count);

        AnswerPanel.SetActive(false);
        BeginRound(0);
    }

    // ===================================================================
    // Update: физиология и клики
    // ===================================================================

    private void Update()
    {
        UpdatePhysiology();

        if (Input.GetMouseButtonDown(0) && !(ui != null && ui.ConsumesClick))
        {
            if (isTyping) isTyping = false;
            else if (isWaitingForClick) isWaitingForClick = false;
        }
    }

    /// <summary>
    /// Показатели = базовая линия + реакция (быстрый подъём, медленный спад) + естественное дрожание.
    /// Никакой случайности "от балды": всё, что видит игрок, следует из SuspectModel.
    /// </summary>
    private void UpdatePhysiology()
    {
        if (_model == null) return;

        float t = Time.time;
        float rt = t - _reactStart;

        float excP = 0f, excU = 0f;
        if (rt >= 0f)
        {
            excP = _peakPulse * 1.27f * (1f - Mathf.Exp(-rt / 0.35f)) * Mathf.Exp(-rt / 5.5f);
            excU = _peakPupil * 1.27f * (1f - Mathf.Exp(-rt / 0.25f)) * Mathf.Exp(-rt / 4.0f);
        }

        float jp = (Mathf.PerlinNoise(t * 0.7f, _seed) - 0.5f) * 2f * _model.jitterPulse;
        float ju = (Mathf.PerlinNoise(t * 0.9f, _seed + 5f) - 0.5f) * 2f * _model.jitterPupil;

        bool drift = t < _noiseUntil;
        float np = drift ? (Mathf.PerlinNoise(t * 5f, _seed + 9f) - 0.5f) * 14f : 0f;
        float nu = drift ? (Mathf.PerlinNoise(t * 4f, _seed + 13f) - 0.5f) * 0.10f : 0f;

        float pulse = _model.basePulse + excP + jp + np;
        float pupil = Mathf.Clamp01(_model.basePupil + excU + ju + nu);

        if (eyeBehaviour != null) eyeBehaviour.SetPupilTarget(pupil);
        if (ui != null)
        {
            ui.SetStats(pulse, pupil, _delay);
            ui.SetSignalUnreliable(drift);
        }
    }

    private void TriggerReaction(float pulseDelta, float pupilDelta)
    {
        _reactStart = Time.time;
        _peakPulse = pulseDelta;
        _peakPupil = pupilDelta;
    }

    // ===================================================================
    // Раунды
    // ===================================================================

    private void BeginRound(int r)
    {
        if (r >= _roundQuestions.Count)
        {
            QuestManager.Instance.CompleteStep(2);
            StartCoroutine(ShowFinalResult());
            return;
        }

        _round = r;
        StartCoroutine(RoundRoutine(r));
    }

    private float DriftChance()
    {
        return 0.20f + 0.06f * (GameState.Day - 1);
    }

    private IEnumerator RoundRoutine(int r)
    {
        // Случайное событие: помехи сигнала (не в первом и не в последнем раунде).
        if (r >= 1 && r <= 3 && _drifts < 2 && Random.value < DriftChance())
        {
            _drifts++;
            yield return DriftEvent();
        }

        _delay = 0f;
        ui.SetRound(r, _roundQuestions.Count);
        ui.SetExpected(null);
        dialogueText.text = "";
        AnswerPanel.SetActive(false);
        QuestionPanel.SetActive(true);
        ui.ShowQuestions(_roundQuestions[r], OnQuestionChosen);
    }

    private IEnumerator DriftEvent()
    {
        QuestionPanel.SetActive(false);
        AnswerPanel.SetActive(false);

        int hits = -1;
        yield return ui.RunCalibration(6, 1.7f, h => hits = h);

        if (hits >= 5)
        {
            _preciseNext = true;
            ui.Banner(Loc.T("CALIBRATED: the next reading is exact", "КАЛИБРОВКА: следующее измерение точное"), Green);
        }
        else if (hits >= 3)
        {
            ui.Banner(Loc.T("Signal stabilized", "Сигнал стабилизирован"), Amber);
        }
        else
        {
            _unreliableNext = true;
            ui.Banner(Loc.T("SIGNAL LOST: the next reading will be unreliable", "СИГНАЛ ПОТЕРЯН: следующее измерение ненадёжно"), Red);
        }

        yield return new WaitForSeconds(1.2f);
    }

    private void OnQuestionChosen(int index)
    {
        if (source != null && buttonChooseSound != null) source.PlayOneShot(buttonChooseSound);
        ui.LockQuestions();
        StartCoroutine(AnswerRoutine(_roundQuestions[_round][index]));
    }

    // ===================================================================
    // Один вопрос: пауза -> реакция -> ответ -> измерение
    // ===================================================================

    private IEnumerator AnswerRoutine(QuestionDef q)
    {
        int round = _round;
        dialogueText.text = "";
        QuestionPanel.SetActive(false);
        AnswerPanel.SetActive(true);

        Reading rd = _model.Roll(q, round, _unreliableNext, _preciseNext);
        _unreliableNext = false;
        _preciseNext = false;

        // Прибор показывает, что сделало бы тело человека на такой вопрос.
        ui.SetExpected(q);

        yield return TypeLine(q.text, InterrogationUI.Detective, true);
        if (DialogueLog.Instance != null) DialogueLog.Instance.AddDetectiveMessage(q.text);

        // Пауза перед ответом: шкала задержки растёт в реальном времени.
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

        // Тело реагирует в момент ответа.
        TriggerReaction(rd.pulse, rd.pupil);
        if (rd.unreliable) _noiseUntil = Time.time + 9f;

        string answer = _model.isReplicant ? q.replicantAnswer : q.humanAnswer;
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

        // Измерение: карточка в деле + запись в доказательства.
        var result = new RoundResult { round = round, question = q, reading = rd };
        _results.Add(result);
        ui.ShowReading(round, q, rd);
        ui.SetEvidence(round, rd.State);

        MaybeSpawnMicroExpression(round, q, rd);

        yield return WaitForClick();
        ui.HideMicro();

        BeginRound(round + 1);
    }

    /// <summary>
    /// Микровыражение: на экране мелькает метка. Успеть кликнуть = подтвердить осечку.
    /// Метка чаще появляется там, где осечка скрыта (тонкая), иногда это ложная тревога.
    /// </summary>
    private void MaybeSpawnMicroExpression(int round, QuestionDef q, Reading rd)
    {
        float chance;
        bool real;
        if (rd.hidden != Anomaly.None) { chance = 0.85f; real = true; }
        else if (rd.anomaly != Anomaly.None || (rd.unreliable && rd.hidden != Anomaly.None)) { chance = 0.55f; real = true; }
        else { chance = 0.06f; real = false; }

        if (Random.value > chance) return;

        ui.ShowMicro(3.2f, clicked =>
        {
            if (!clicked) return;

            if (real && !rd.confirmed)
            {
                rd.confirmed = true;
                rd.confirmedTell = rd.anomaly != Anomaly.None ? rd.anomaly : rd.hidden;
                ui.FloatText(Loc.T("TELL CAPTURED: ", "ОСЕЧКА ПОЙМАНА: ") + InterrogationUI.AnomalyName(rd.confirmedTell), Red);
                ui.SetEvidence(round, EvidenceState.Confirmed);
                ui.ShowReading(round, q, rd);
            }
            else
            {
                ui.FloatText(Loc.T("NOTHING FOUND", "НИЧЕГО НЕ НАЙДЕНО"), new Color(0.65f, 0.7f, 0.76f));
            }
        });
    }

    // ===================================================================
    // Печать текста
    // ===================================================================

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

    // ===================================================================
    // Финал
    // ===================================================================

    private IEnumerator ShowFinalResult()
    {
        QuestionPanel.SetActive(false);
        statsPanel.SetActive(false);
        FinalChoicePanel.SetActive(false);
        AnswerPanel.SetActive(false);            // пустое облако не висит
        dialogueText.text = "";
        if (finalStatsText != null) finalStatsText.text = "";

        StartCoroutine(FinalAmbience());          // музыка и виньетка нарастают параллельно

        string endLine = PauseMenu.CurrentLanguage == PauseMenu.Language.English
            ? "The interrogation is over..."
            : "Допрос окончен...";

        string verdictLine = PauseMenu.CurrentLanguage == PauseMenu.Language.English
            ? "What is your final verdict?"
            : "Каков твой окончательный вердикт?";

        yield return new WaitForSeconds(0.4f);
        AnswerPanel.SetActive(true);
        yield return TypeLine(endLine, -1, true);
        yield return new WaitForSeconds(0.3f);

        ShowFinalSummary();

        yield return new WaitForSeconds(0.3f);
        yield return TypeLine(verdictLine, -1, true);

        FinalChoicePanel.SetActive(true);
        if (tapeButton != null)
        {
            tapeButton.gameObject.SetActive(GameState.TapeLoaded);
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

    private void ShowFinalSummary()
    {
        if (ui != null) ui.SetEvidenceSummary(_results);
    }

    /// <summary>Кнопка "Прослушать запись": прячет панель вердикта и переводит камеру на компьютер.</summary>
    public void EbalsaGryzno()
    {
        if (PcScreenSwitcher.Instance != null) PcScreenSwitcher.Instance.RequestVoice();
        FinalChoicePanel.SetActive(false);
        StartCoroutine(tranz.TransitionToTarget());
    }

    private void OnFinalChoice(bool isReplicant)
    {
        iScHOICErEPLICANT = isReplicant;
        GameState.RecordVerdict(isReplicant, GameState.SuspectIsReplicant);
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
    }
}

// Классы ниже используют Connection (SQLite) и ASDSAD (журнал ответов).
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

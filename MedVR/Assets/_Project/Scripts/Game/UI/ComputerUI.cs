using System.Collections;
using System.Collections.Generic;
using MedGames;
using MedTotemGames.MedPulmaoRaioX;
using Nato.StateMachine;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class ComputerUI : MonoBehaviour
{
    public TextMeshProUGUI PatientNameText;
    public TextMeshProUGUI PatientAgeText;
    public TextMeshProUGUI PatientGenreText;
    public TextMeshProUGUI PatientTriageReportText;
    public TextMeshProUGUI PatientSymptomText;
    public TextMeshProUGUI ReportHourText;
    public TextMeshProUGUI PatientEmergencyCode;
    public TextMeshProUGUI SymptomTitleText;
    public CanvasGroup DisplayCanvasGroup;

    [Header("Score Panel")]
    public GameObject ScorePanel;

    public TextMeshProUGUI SymptomScoreText;
    public TextMeshProUGUI DiseaseScoreText;
    public TextMeshProUGUI FinalScoreText;

    public Button SymptomButtonPrefab;
    public Transform SymptomContainer;
    private List<Button> spawnedButtons = new List<Button>();

    [SerializeField] private DiseaseList allPossibleDiseases;

    private PatientController activePatient;
    private int currentPhraseIndex = 0;

    public GameObject EndingConsultationPanel;
    public TextMeshProUGUI ConsultationText;

    public AudioSource audioSource;
    public AudioClip SFX_Success;
    public AudioClip SFX_Error;
    public GameObject ComputerPanel;

    public System.Action OnOptionsDisplayed;
    public System.Action OnCorrectSymptomSelected;

    public int ScoreSymptomCorrect = 0;
    public int ScoreSymptomInCorrect = 0;
    public int ScoreDiseaseCorrect = 0;
    public int ScoreDiseaseInCorrect = 0;
    public int FinalScore;

    public Button ShowRankingButton;

    public UnityEvent OnFinalScoreShowed;

    public void Reset()
    {
        ScoreSymptomCorrect = 0;
        ScoreSymptomInCorrect = 0;
        ScoreDiseaseCorrect = 0;
        ScoreDiseaseInCorrect = 0;
        FinalScore = 0;
        ClearAllText();
        ComputerPanel.SetActive(false);
        ScorePanel.SetActive(false);
        ClearAllButtons();
        ClearAllSymptoms();
        activePatient = null;
        if (XRayPanel != null) XRayPanel.Close();
        if (NegatoscopeCamera != null) NegatoscopeCamera.SetActive(false);
        if (FindingInfoText != null) FindingInfoText.gameObject.SetActive(false);
    }

    public void Setup(PatientData patient, DiseaseData disease)
    {
        PatientNameText.text = $"Nome: {patient.Name}";
        PatientAgeText.text = $"Idade: {patient.Age}";
        PatientGenreText.text = $"Gênero: {patient.Genre}";
        PatientTriageReportText.text = $"Triagem: {disease.DiseaseTriage[Random.Range(0, disease.DiseaseTriage.Length)]}";
        ReportHourText.text = $"Horário: {System.DateTime.Now:dd/MM/yy HH:mm}";
        PatientEmergencyCode.text = $"Código: {disease.EmergencyCode}";
        EndingConsultationPanel.SetActive(false);
        if (FindingInfoText != null) FindingInfoText.gameObject.SetActive(false);
        ComputerPanel.SetActive(true);
    }

    public void ClearAllText()
    {
        PatientNameText.text = "";
        PatientAgeText.text = "";
        PatientGenreText.text = "";
        PatientTriageReportText.text = "";
        PatientSymptomText.text = "Sintomas";
        PatientEmergencyCode.text = "";
        SymptomTitleText.text = "";
        ReportHourText.text = "";
        ConsultationText.text = "";
    }

    public void HideDisplay()
    {
        DisplayCanvasGroup.alpha = 0;
    }

    public void ShowDisplay()
    {
        DisplayCanvasGroup.alpha = 1;
    }

    public void BeginConsultation(PatientController patient)
    {
        GameManager.Instance.OnConsultation = true;
        activePatient = patient;
        currentPhraseIndex = 0;

        PatientNameText.text = $"Nome: {patient.currentPatient.Name}";
        PatientAgeText.text = $"Idade: {patient.currentPatient.Age}";
        PatientGenreText.text = $"Gênero: {patient.currentPatient.Genre}";
        PatientTriageReportText.text = $"Triagem: {patient.currentDisease.DiseaseTriage[Random.Range(0, patient.currentDisease.DiseaseTriage.Length)]}";
        PatientEmergencyCode.text = $"Código: {patient.currentDisease.EmergencyCode}";

        ClearAllSymptoms();
        PlayNextStep();
    }

    private void PlayNextStep()
    {
        ClearAllButtons();
        if (CurrentLungCase != null && XRayPanel != null)
        {
            // Raio-X de pulmão: o paciente conta a queixa (indica a região) e o raio-X abre no computador.
            SymptomTitleText.text = "Ouvindo paciente...";
            activePatient.Speak(0, ShowXRay);
            return;
        }

        if (currentPhraseIndex < activePatient.currentDisease.Phrases.Count)
        {
            SymptomTitleText.text = "Ouvindo paciente...";
            activePatient.Speak(currentPhraseIndex, () => ShowOptions());
        }
        else
        {
            ShowDiagnosisPhase();
        }
    }

    // ------------------------------------------------------------------ RAIO-X DE PULMÃO

    [Header("Raio-X de Pulmão")]
    public LungXRayComputerPanel XRayPanel;
    [Tooltip("Opcional: câmera que olha para o negatoscópio. Preenchida = o raio-X abre na parede, não no computador.")]
    public GameObject NegatoscopeCamera;
    [Tooltip("Label com o nome e a explicação do achado, mostrada no painel final quando o jogador erra.")]
    public TextMeshProUGUI FindingInfoText;
    public string CorrectDiagnosisText = "Diagnóstico correto!\nO paciente agradece.";
    public string WrongDiagnosisText = "Diagnóstico errado!";
    [Tooltip("{0} = nome do achado, {1} = descrição.")]
    public string FindingInfoFormat = "<color=#D9EA19>{0}</color>\n{1}";

    [Tooltip("Quanto o texto do painel final sobe quando o jogador erra (abre espaço para a label do achado).")]
    public float WrongTextLift = 1.2f;
    [Tooltip("Confete, estrelas etc. do painel final: só aparecem quando o jogador acerta.")]
    public List<GameObject> CelebrationObjects = new List<GameObject>();
    private Vector2? consultationTextBasePos;

    public LungCase CurrentLungCase { get; private set; }

    public void SetLungCase(LungCase lungCase)
    {
        CurrentLungCase = lungCase;
        // Versão negatoscópio: carrega a imagem já na chamada do paciente, para não travar a virada da câmera.
        if (NegatoscopeCamera != null && XRayPanel != null) XRayPanel.Preload(lungCase);
    }

    private void ShowXRay()
    {
        if (NegatoscopeCamera != null)
        {
            // Versão negatoscópio: o médico vira para a parede em vez de voltar ao computador.
            GameManager.Instance.EnableDoctorCamera(false);
            NegatoscopeCamera.SetActive(true);
        }
        else
            OnOptionsDisplayed?.Invoke();
        SymptomTitleText.text = "";
        PatientSymptomText.text = "Exame: Raio-X de tórax (PA)";
        PatientData p = activePatient.currentPatient;
        XRayPanel.AllowNormalAnswer = GameManager.Instance.IncludeNormalLungs;
        XRayPanel.PatientLine = $"{p.Name.ToUpperInvariant()}  •  {p.Age} ANOS  •  CÓDIGO {activePatient.currentDisease.EmergencyCode.ToString().ToUpperInvariant()}";
        XRayPanel.Open(CurrentLungCase, OnXRayAnswered);
    }

    private void OnXRayAnswered(bool isCorrect)
    {
        XRayPanel.Close();
        if (isCorrect)
        {
            ScoreDiseaseCorrect++;
            audioSource.PlayOneShot(SFX_Success);
        }
        else
        {
            ScoreDiseaseInCorrect++;
            audioSource.PlayOneShot(SFX_Error);
        }

        // Uma pergunta só: a resposta e o efeito já apareceram no raio-X; o CONTINUAR leva direto ao ranking.
        if (GameManager.Instance.MaxQuestion <= 1)
        {
            activePatient.enabled = false;
            GameManager.Instance.OnConsultation = false;
            GameManager.Instance.ShowSubtitle("", -1f);
            if (isCorrect && GameManager.Instance.CurrentUniversity != null)
                JsonDatabaseManager.Instance.UniversityDatabase.AddScoreAndSave(GameManager.Instance.CurrentUniversity, points: 1);
            OnClickShowRankingButton();
            return;
        }

        LungFinding finding = CurrentLungCase.Finding;
        ClearAllButtons();
        ClearAllText();
        ComputerPanel.SetActive(false);
        GameManager.Instance.ShowSubtitle("", -1f);
        ConsultationText.text = isCorrect ? CorrectDiagnosisText : WrongDiagnosisText;
        if (consultationTextBasePos == null) consultationTextBasePos = ConsultationText.rectTransform.anchoredPosition;
        // No erro o texto sobe um pouco para caber a explicação do achado entre ele e o botão.
        ConsultationText.rectTransform.anchoredPosition = consultationTextBasePos.Value + (isCorrect ? Vector2.zero : new Vector2(0f, WrongTextLift));
        foreach (GameObject go in CelebrationObjects)
            if (go != null) go.SetActive(isCorrect);
        if (FindingInfoText != null)
        {
            FindingInfoText.gameObject.SetActive(!isCorrect);
            FindingInfoText.text = finding != null ? string.Format(FindingInfoFormat, finding.name, finding.description) : "";
        }
        activePatient.enabled = false;
        GameManager.Instance.OnConsultation = false;

        if (GameManager.Instance.MaxQuestion > 1)
        {
            if (GameManager.Instance.IsLastPatient())
                StartCoroutine(AutoNextPatientRoutine());
            else
                EndingConsultationPanel.SetActive(true);
        }
        else
        {
            EndingConsultationPanel.SetActive(true);
            if (isCorrect && GameManager.Instance.CurrentUniversity != null)
                JsonDatabaseManager.Instance.UniversityDatabase.AddScoreAndSave(GameManager.Instance.CurrentUniversity, points: 1);
        }
    }

    private void ShowOptions()
    {
        OnOptionsDisplayed?.Invoke();

        SymptomTitleText.text = "Qual o sintoma?";
        var options = activePatient.currentDisease.Phrases[currentPhraseIndex].Options;
        foreach (var opt in options)
        {
            Button btn = Instantiate(SymptomButtonPrefab, SymptomContainer);
            btn.GetComponentInChildren<TextMeshProUGUI>().text = opt.SymptomName;
            btn.onClick.AddListener(() => StartCoroutine(HandleSelection(btn, opt)));
            spawnedButtons.Add(btn);
        }
    }

    private IEnumerator HandleSelection(Button btn, SymptomOption opt)
    {
        SetButtonsInteractable(false);

        btn.GetComponent<Image>().color = opt.IsCorrect ? Color.green : Color.red;

        if (opt.IsCorrect)
        {
            GameManager.Instance.ShowSubtitle("", duration: -1f);
            ScoreSymptomCorrect++;
            audioSource.PlayOneShot(SFX_Success);

            AddSymptom(opt.SymptomName);
            currentPhraseIndex++;
            yield return new WaitForSeconds(0.5f);
            if (currentPhraseIndex < activePatient.currentDisease.Phrases.Count)
            {
                OnCorrectSymptomSelected?.Invoke();
                yield return new WaitForSeconds(1.3f);
            }

            PlayNextStep();
        }
        else
        {
            ScoreSymptomInCorrect++;
            audioSource.PlayOneShot(SFX_Error);

            yield return new WaitForSeconds(0.5f);

            btn.GetComponent<Image>().color = Color.white;

            SetButtonsInteractable(true);
        }
    }

    private void ShowDiagnosisPhase()
    {
        OnOptionsDisplayed?.Invoke();
        SymptomTitleText.text = "Qual é o seu diagnóstico?";
        ClearAllButtons();

        List<DiseaseData> options = GetRandomDiseases(3);

        foreach (var disease in options)
        {
            Button btn = Instantiate(SymptomButtonPrefab, SymptomContainer);
            btn.GetComponentInChildren<TextMeshProUGUI>().text = disease.DiseaseName;

            btn.onClick.AddListener(() => StartCoroutine(HandleDiagnosisSelection(btn, disease == activePatient.currentDisease)));
            spawnedButtons.Add(btn);
        }
    }

    private IEnumerator HandleDiagnosisSelection(Button btn, bool isCorrect)
    {
        SetButtonsInteractable(false);

        btn.GetComponent<Image>().color = isCorrect ? Color.green : Color.red;

        yield return new WaitForSeconds(1.0f);

        if (isCorrect)
        {
            ScoreDiseaseCorrect++;
            audioSource.PlayOneShot(SFX_Success);

            ClearAllButtons();
            ClearAllText();
            ComputerPanel.SetActive(false);
            ConsultationText.text = "Diagnóstico correto! O paciente agradece.";
            activePatient.enabled = false;
            GameManager.Instance.OnConsultation = false;

            if (GameManager.Instance.MaxQuestion > 1)
            {
                if (GameManager.Instance.IsLastPatient())
                    StartCoroutine(AutoNextPatientRoutine());
                else
                    EndingConsultationPanel.SetActive(true);
            }
            else
            {
                EndingConsultationPanel.SetActive(true);
                if (GameManager.Instance.CurrentUniversity != null)
                    JsonDatabaseManager.Instance.UniversityDatabase.AddScoreAndSave(GameManager.Instance.CurrentUniversity, points: 1);
            }
        }
        else
        {
            ScoreDiseaseInCorrect++;
            audioSource.PlayOneShot(SFX_Error);

            btn.GetComponent<Image>().color = Color.white;
            SetButtonsInteractable(true);
        }
    }

    private IEnumerator AutoNextPatientRoutine()
    {
        yield return new WaitForSeconds(0.15f);
        GameManager.Instance.CallNextPatient();
    }

    private void SetButtonsInteractable(bool isInteractable)
    {
        foreach (Button btn in spawnedButtons)
        {
            if (btn != null)
            {
                btn.interactable = isInteractable;
            }
        }
    }

    private List<DiseaseData> GetRandomDiseases(int count)
    {
        List<DiseaseData> result = new List<DiseaseData> { activePatient.currentDisease };

        var others = new List<DiseaseData>(allPossibleDiseases.AllDiseases);
        others.Remove(activePatient.currentDisease);

        for (int i = 0; i < others.Count; i++)
        {
            int rnd = Random.Range(i, others.Count);
            DiseaseData temp = others[i];
            others[i] = others[rnd];
            others[rnd] = temp;
        }

        while (result.Count < count && others.Count > 0)
        {
            result.Add(others[0]);
            others.RemoveAt(0);
        }

        for (int i = 0; i < result.Count; i++)
        {
            int rnd = Random.Range(i, result.Count);
            DiseaseData temp = result[i];
            result[i] = result[rnd];
            result[rnd] = temp;
        }

        return result;
    }

    private void FinalDiagnosis(bool isCorrect)
    {
        EndingConsultationPanel.SetActive(true);
        ConsultationText.text = isCorrect ? "Diagnóstico correto! O paciente agradece." : "Diagnóstico incorreto. Tente novamente.";
        ClearAllButtons();
        ClearAllText();
        GameManager.Instance.OnConsultation = false;

    }

    public void AddSymptom(string symptom) => PatientSymptomText.text += (PatientSymptomText.text == "" ? "" : ", ") + symptom;
    public void ClearAllSymptoms() => PatientSymptomText.text = "Sintomas:";
    private void ClearAllButtons()
    {
        foreach (var b in spawnedButtons)
        {
            b.onClick.RemoveAllListeners();
            Destroy(b.gameObject);
        }
        spawnedButtons.Clear();
    }

    public void ShowScorePanel()
    {
        OnFinalScoreShowed?.Invoke();
        ScorePanel.SetActive(true);
        SymptomScoreText.text = $"Acertos: {ScoreSymptomCorrect}     Erros: {ScoreSymptomInCorrect}";
        DiseaseScoreText.text = $"Acertos: {ScoreDiseaseCorrect}     Erros: {ScoreDiseaseInCorrect}";

        FinalScore = (ScoreSymptomCorrect - ScoreSymptomInCorrect) + (ScoreDiseaseCorrect - ScoreDiseaseInCorrect);
        if (FinalScore <= 0)
            FinalScore = 0;
        FinalScoreText.text = $"{FinalScore}";

        if (GameManager.Instance.CurrentUniversity != null)
            JsonDatabaseManager.Instance.UniversityDatabase.AddScoreAndSave(GameManager.Instance.CurrentUniversity, FinalScore);
    }

    public void OnClickShowRankingButton()
    {
        UIRankingState rankingState = UIStates.Instance.RankingState;
        UIStateManager.Instance.StateMachine.TransitionTo(rankingState);
        rankingState.Manager.UIPanels.RankingUI.SetButtonText("Continuar");
        rankingState.Manager.UIPanels.RankingUI.BackButton.onClick.AddListener(() =>
        {
            GameManager.Instance.Reset();
        });
    }
}

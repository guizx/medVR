using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using UnityEngine.Events;

public class PatientController : MonoBehaviour
{
    [Header("Data")]
    public PatientData currentPatient;
    public DiseaseData currentDisease;

    [Header("Settings")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private Animator patientAnimator;
    public float maxMouthOpen = 1f;
    public float mouthSpeedLerp = 10f;
    private Coroutine speechRoutine;

    public BoxCollider BoxColliderObject;

    public UnityEvent OnConsultationStarted;
    public UnityEvent OnReset;

    public void Setup(PatientData patientData, DiseaseData diseaseData)
    {
        currentPatient = patientData;
        currentDisease = diseaseData;
    }

    private void OnEnable()
    {
        BoxColliderObject = GetComponent<BoxCollider>();
        patientAnimator.SetFloat("ih", 0f);

        if (BoxColliderObject != null)
        {
            BoxColliderObject.gameObject.SetActive(true);
        }
    }

    private void OnDisable()
    {
        patientAnimator.SetFloat("ih", 0);
        if (speechRoutine != null)
        {
            StopCoroutine(speechRoutine);
            speechRoutine = null;
        }

        audioSource.Stop();
    }

    public void StartConsultation()
    {
        if (!GameManager.Instance.OnConsultation)
            GameManager.Instance.ComputerUI.BeginConsultation(this);

        GetComponent<BoxCollider>().enabled = false;
        OnConsultationStarted?.Invoke();
    }

    public void Speak(int phraseIndex, Action onFinished)
    {
        if (!GameManager.Instance.OnConsultation)
            return;

        if (speechRoutine != null)
            StopCoroutine(speechRoutine);

        speechRoutine = StartCoroutine(PlayPhraseRoutine(
            currentDisease.Phrases[phraseIndex],
            onFinished));
    }

    [Header("Lip sync pelo texto (sem áudio)")]
    [Tooltip("Segundos por letra da fala.")]
    public float secondsPerChar = 0.055f;
    public float minSpeechDuration = 1.5f;
    [Tooltip("Pausa extra em vírgula/ponto.")]
    public float punctuationPause = 0.18f;

    private bool UseAudioLipSync(PatientPhrase data) =>
        data.PhraseSFX != null && !GameManager.Instance.DisableAudio;

    private IEnumerator PlayPhraseRoutine(PatientPhrase data, Action onFinished)
    {
        if (!UseAudioLipSync(data))
        {
            yield return TextLipSyncRoutine(data.Phrase);
            onFinished?.Invoke();
            yield break;
        }

        if (data.PhraseSFX != null)
        {
            audioSource.clip = data.PhraseSFX;
            audioSource.Play();
        }

        float duration = data.PhraseSFX != null ? data.PhraseSFX.length : 2.0f;
        GameManager.Instance.ShowSubtitle(data.Phrase, -1f);

        float timer = 0f;
        float[] spectrum = new float[256];
        float currentMouthValue = 0f;

        while (timer < duration)
        {
            if (data.PhraseSFX != null)
            {
                audioSource.GetOutputData(spectrum, 0);
                float peak = 0f;
                foreach (float s in spectrum) peak = Mathf.Max(peak, Mathf.Abs(s));

                float targetValue = Mathf.Clamp(peak * mouthSpeedLerp, 0f, maxMouthOpen);
                currentMouthValue = Mathf.Lerp(currentMouthValue, targetValue, Time.deltaTime * mouthSpeedLerp);
                patientAnimator.SetFloat("ih", currentMouthValue);
            }
            timer += Time.deltaTime;
            yield return null;
        }

        patientAnimator.SetFloat("ih", 0f);
        onFinished?.Invoke();
    }

    /// <summary>
    /// Boca segue o texto: vogais abrem, consoantes semi-abrem, espaço e pontuação fecham.
    /// A legenda vai aparecendo letra a letra junto com a boca.
    /// </summary>
    private IEnumerator TextLipSyncRoutine(string phrase)
    {
        phrase ??= "";
        float current = 0f;
        float total = Mathf.Max(minSpeechDuration, phrase.Length * secondsPerChar);
        float perChar = phrase.Length > 0 ? total / phrase.Length : total;
        GameManager.Instance.ShowSubtitle(phrase, -1f);

        for (int i = 0; i < phrase.Length; i++)
        {
            char c = char.ToLowerInvariant(phrase[i]);
            float target;
            float hold = perChar;
            if ("aáàâãeéêoóôõ".IndexOf(c) >= 0) target = maxMouthOpen;
            else if ("iíuú".IndexOf(c) >= 0) target = maxMouthOpen * 0.6f;
            else if (char.IsLetter(c)) target = maxMouthOpen * 0.3f;
            else
            {
                target = 0f;
                if (".,!?;:".IndexOf(c) >= 0) hold += punctuationPause;
            }
            // Variação para não parecer robótico.
            target *= UnityEngine.Random.Range(0.8f, 1f);


            float t = 0f;
            while (t < hold)
            {
                current = Mathf.Lerp(current, target, Time.deltaTime * mouthSpeedLerp * 2f);
                patientAnimator.SetFloat("ih", current);
                t += Time.deltaTime;
                yield return null;
            }
        }

        GameManager.Instance.ShowSubtitle(phrase, -1f);
        float close = 0f;
        while (close < 0.2f)
        {
            current = Mathf.Lerp(current, 0f, Time.deltaTime * mouthSpeedLerp);
            patientAnimator.SetFloat("ih", current);
            close += Time.deltaTime;
            yield return null;
        }
        patientAnimator.SetFloat("ih", 0f);
        yield return new WaitForSeconds(0.6f);
    }

    public void Reset()
    {
        if (speechRoutine != null)
            StopCoroutine(speechRoutine);
        audioSource.Stop();
        GameManager.Instance.ShowSubtitle("", 0f);
        OnReset?.Invoke();
        GetComponent<BoxCollider>().enabled = true;
        if (gameObject.activeInHierarchy)
            patientAnimator.SetFloat("ih", 0f);

    }
}
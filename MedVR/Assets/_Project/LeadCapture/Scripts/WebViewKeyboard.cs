using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MedTotemGames
{
    /// <summary>
    /// Teclado virtual da webview. As teclas são criadas a partir de um modelo ao iniciar.
    /// </summary>
    public class WebViewKeyboard : MonoBehaviour
    {
        private const string Shift = "MAIÚSC";
        private const string Backspace = "APAGAR";
        private const string Symbols = "#+=áé";
        private const string Letters = "ABC";
        private const string Space = "ESPAÇO";
        private const string Done = "OK";

        private static readonly string[][] LetterRows =
        {
            new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" },
            new[] { "q", "w", "e", "r", "t", "y", "u", "i", "o", "p" },
            new[] { "a", "s", "d", "f", "g", "h", "j", "k", "l", "ç" },
            new[] { Shift, "z", "x", "c", "v", "b", "n", "m", Backspace },
            new[] { Symbols, "@", "_", Space, "-", ".", ".com", Done }
        };

        private static readonly string[][] SymbolRows =
        {
            new[] { "!", "#", "$", "%", "&", "*", "(", ")", "+", "=" },
            new[] { "á", "à", "â", "ã", "é", "ê", "í", "ó", "ô", "õ" },
            new[] { "ú", "ü", "/", "\\", ":", ";", "'", "\"", "?", "," },
            new[] { Shift, "<", ">", "[", "]", "{", "}", "|", Backspace },
            new[] { Letters, "@", "_", Space, "-", ".", "~", Done }
        };

        [SerializeField] private Button keyTemplate;
        [SerializeField] private HorizontalLayoutGroup rowTemplate;
        [SerializeField] private Color keyColor = Color.white;
        [SerializeField] private Color activeColor = Color.yellow;

        private readonly Dictionary<TextMeshProUGUI, string> characterKeys = new Dictionary<TextMeshProUGUI, string>();
        private readonly List<Graphic> shiftKeys = new List<Graphic>();
        private readonly List<GameObject> letterRows = new List<GameObject>();
        private readonly List<GameObject> symbolRows = new List<GameObject>();
        private bool isShifted;

        public event Action<string> TextPressed;
        public event Action BackspacePressed;
        public event Action DonePressed;

        private void Awake()
        {
            CreateRows(LetterRows, letterRows);
            CreateRows(SymbolRows, symbolRows);
        }

        public void Show()
        {
            gameObject.SetActive(true);
            ShowSymbols(false);
            SetShift(false);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private void CreateRows(string[][] rows, List<GameObject> created)
        {
            foreach (string[] keys in rows)
            {
                HorizontalLayoutGroup row = Instantiate(rowTemplate, rowTemplate.transform.parent);
                row.gameObject.SetActive(true);
                created.Add(row.gameObject);

                foreach (string key in keys)
                {
                    CreateKey(key, row.transform);
                }
            }
        }

        private void CreateKey(string key, Transform parent)
        {
            Button button = Instantiate(keyTemplate, parent);
            button.name = key;
            button.gameObject.SetActive(true);
            button.targetGraphic.color = key == Done ? activeColor : keyColor;
            button.GetComponent<LayoutElement>().flexibleWidth = GetWidth(key);
            button.onClick.AddListener(() => Press(key));

            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.text = key;

            if (key == Done)
            {
                label.color = Color.black;
            }
            else if (key == Shift)
            {
                shiftKeys.Add(button.targetGraphic);
            }
            else if (key.Length == 1)
            {
                characterKeys.Add(label, key);
            }
        }

        private static float GetWidth(string key)
        {
            switch (key)
            {
                case Space:
                    return 3f;
                case Shift:
                case Backspace:
                case Symbols:
                case Letters:
                case Done:
                    return 1.6f;
                case ".com":
                    return 1.3f;
                default:
                    return 1f;
            }
        }

        private void Press(string key)
        {
            switch (key)
            {
                case Shift:
                    SetShift(!isShifted);
                    break;
                case Symbols:
                    ShowSymbols(true);
                    break;
                case Letters:
                    ShowSymbols(false);
                    break;
                case Backspace:
                    BackspacePressed?.Invoke();
                    break;
                case Done:
                    DonePressed?.Invoke();
                    break;
                case Space:
                    TextPressed?.Invoke(" ");
                    break;
                default:
                    TextPressed?.Invoke(isShifted && key.Length == 1 ? key.ToUpperInvariant() : key);
                    if (isShifted)
                    {
                        SetShift(false);
                    }
                    break;
            }
        }

        private void ShowSymbols(bool value)
        {
            letterRows.ForEach(row => row.SetActive(!value));
            symbolRows.ForEach(row => row.SetActive(value));
        }

        private void SetShift(bool value)
        {
            isShifted = value;
            shiftKeys.ForEach(graphic => graphic.color = value ? activeColor : keyColor);
            foreach (KeyValuePair<TextMeshProUGUI, string> key in characterKeys)
            {
                key.Key.text = value ? key.Value.ToUpperInvariant() : key.Value;
            }
        }
    }
}

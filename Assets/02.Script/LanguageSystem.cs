using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
public enum Language
{
    Korean,
    English,
    Japanese
}

public class LanguageSystem : MonoBehaviour
{
    private static LanguageSystem _instance;
    public static LanguageSystem Instance
    {
        get
        {
            if (_instance == null)
            {
                // 1. 씬에서 기존 인스턴스를 찾아봅니다.
                _instance = FindAnyObjectByType<LanguageSystem>();

                // 2. 씬에 인스턴스가 없다면 새로 생성합니다.
                if (_instance == null)
                {
                    GameObject singletonObject = new GameObject("LanguageSystem");
                    _instance = singletonObject.AddComponent<LanguageSystem>();
                }
            }
            return _instance;
        }
    }
    

    [Header("Language Settings")]
    [Tooltip("현재 게임에서 사용할 언어를 설정합니다.")]
    public Language currentLanguage = Language.Korean;
    public static event Action OnLanguageChanged;

    [Header("Data Files")]
    [Tooltip("로딩할 CSV 파일들의 이름을 입력하세요.")]
    private List<string> dataFileNames = new List<string>
    {
        "textSetting.csv"
    }; // 여러 파일 이름을 받을 리스트

    private Dictionary<Language, Dictionary<string, string>> allLanguageData;

    void Awake()
    {
        LoadLocalizationData();
        if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }
    }

    public void ChangeLanguage(Language newLanguage)
    {
        currentLanguage = newLanguage;
        // 언어가 변경되었음을 모든 구독자에게 알림
        OnLanguageChanged?.Invoke();
#if UNITY_EDITOR
        Debug.Log($"Language changed to: {newLanguage}");
#endif
    }

    // 한국어 옵션의 이벤트에서 호출한다.
    public void SelectKorean() => ChangeLanguage(Language.Korean);

    // 영어 옵션의 이벤트에서 호출한다.
    public void SelectEnglish() => ChangeLanguage(Language.English);

    public string GetText(string key)
    {
        // 현재 언어의 딕셔너리가 존재하고, 그 안에 키가 있는지 확인
        if (allLanguageData != null &&
            allLanguageData.ContainsKey(currentLanguage) &&
            allLanguageData[currentLanguage].ContainsKey(key))
        {
            return allLanguageData[currentLanguage][key];
        }

        Debug.LogWarning($"Localization key not found for language '{currentLanguage}': {key}");
        return $"#{key}";
    }

    private void LoadLocalizationData()
    {
        // 딕셔너리를 먼저 초기화합니다.
        allLanguageData = new Dictionary<Language, Dictionary<string, string>>();
#if UNITY_WEBGL && !UNITY_EDITOR
        // 자동 생성된 데이터 시트를 사용합니다.
        // LanguageDataSheet_KR.Data가 IDictionary<string, string>이므로, Dictionary로 변환해줍니다.
        allLanguageData[Language.Korean] = new Dictionary<string, string>(LanguageDataSheet_KR.Data);
#if UNITY_EDITOR
        Debug.Log("WebGL: Loaded language data from generated data sheet.");
#endif

#else
#endif
        foreach (string fileName in dataFileNames)
        {
            string filePath = Path.Combine(Application.streamingAssetsPath, fileName);

            if (File.Exists(filePath))
            {
                string csvText = File.ReadAllText(filePath);
                ParseCSV(csvText);
            }
            else
            {
                Debug.LogError($"Cannot find localization file: {fileName}");
            }
        }
    }

    private void ParseCSV(string csvText)
    {
        string[] lines = csvText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        if (lines.Length <= 1) return;

        // --- 헤더 분석 ---
        string[] header = lines[0].Split(',');
        // <열 인덱스, 해당 언어 Enum> 맵 생성
        Dictionary<int, Language> columnIndexToLanguage = new Dictionary<int, Language>();
        for (int i = 1; i < header.Length; i++) // 1부터 시작 (0은 Key 열)
        {
            // 헤더의 문자열을 Language Enum으로 변환 시도
            if (Enum.TryParse(header[i].Trim(), out Language lang))
            {
                columnIndexToLanguage[i] = lang;
                // 만약 allLanguageData에 해당 언어 딕셔너리가 없다면 새로 생성
                if (!allLanguageData.ContainsKey(lang))
                {
                    allLanguageData[lang] = new Dictionary<string, string>();
                }
            }
        }

        // --- 데이터 분석 ---
        for (int i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrEmpty(lines[i])) continue;

            //string[] columns = lines[i].Split(',');
            string[] columns = SplitCsvLine(lines[i]);
            string key = columns[0].Trim();

            foreach (var pair in columnIndexToLanguage)
            {
                int colIndex = pair.Key;
                Language lang = pair.Value;
                if (columns.Length > colIndex)
                {
                    //string value = columns[colIndex].Trim().Trim('"');
                    string value = columns[colIndex];
                    allLanguageData[lang][key] = value; // 키가 있으면 덮어쓰고, 없으면 추가
                }
            }
        }
    }
    private string[] SplitCsvLine(string line)
    {
        // 정규표현식을 사용하여 따옴표로 묶인 필드 내부의 쉼표는 무시하고 분리
        Regex csvParser = new Regex(",(?=(?:[^\"]*\"[^\"]*\")*[^\"]*$)");
        string[] columns = csvParser.Split(line);

        // 각 분리된 항목의 양 끝에 있는 공백과 따옴표를 제거
        for (int i = 0; i < columns.Length; i++)
        {
            columns[i] = columns[i].Trim().Trim('"');
        }

        return columns;
    }
}

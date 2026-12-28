using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

[Serializable]
public class GameSaveData
{
    public bool isTelegraphCompleted;
    public bool isLadyCompleted;
    public bool isStudentCompleted;
    public bool isFinalCompleted;
    public List<string> collectedFragments = new List<string>();
}

public static class SaveSystem
{
    private const string SaveFileName = "save.json";
    private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    public static string SaveFilePath => Path.Combine(Application.persistentDataPath, SaveFileName);

    public static GameSaveData Load()
    {
        try
        {
            string path = SaveFilePath;
            if (!File.Exists(path))
            {
                return new GameSaveData();
            }

            string json = File.ReadAllText(path, Utf8NoBom);
            if (string.IsNullOrWhiteSpace(json))
            {
                return new GameSaveData();
            }

            GameSaveData data = JsonUtility.FromJson<GameSaveData>(json);
            if (data == null)
            {
                return new GameSaveData();
            }

            if (data.collectedFragments == null)
            {
                data.collectedFragments = new List<string>();
            }

            return data;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("SaveSystem: не удалось прочитать сохранение, создан новый профиль. Причина: " + ex.Message);
            return new GameSaveData();
        }
    }

    public static void Save(
        bool isTelegraphCompleted,
        bool isLadyCompleted,
        bool isStudentCompleted,
        IEnumerable<string> collectedFragments,
        bool isFinalCompleted = false)
    {
        try
        {
            GameSaveData data = new GameSaveData
            {
                isTelegraphCompleted = isTelegraphCompleted,
                isLadyCompleted = isLadyCompleted,
                isStudentCompleted = isStudentCompleted,
                isFinalCompleted = isFinalCompleted,
                collectedFragments = collectedFragments != null
                    ? new List<string>(collectedFragments)
                    : new List<string>()
            };

            string path = SaveFilePath;
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonUtility.ToJson(data, prettyPrint: true);
            File.WriteAllText(path, json, Utf8NoBom);
        }
        catch (Exception ex)
        {
            Debug.LogError("SaveSystem: ошибка сохранения прогресса: " + ex.Message);
        }
    }

    public static void DeleteSave()
    {
        try
        {
            string path = SaveFilePath;
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("SaveSystem: не удалось удалить файл сохранения: " + ex.Message);
        }
    }
}

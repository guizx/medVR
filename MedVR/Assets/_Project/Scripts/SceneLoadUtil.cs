using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Carrega uma cena pelo nome; se ela não estiver na build, usa a primeira cena da build cujo nome começa
/// com esse nome (ex.: "GameTotem" → "GameTotemNegatoscopio" na build do negatoscópio).
/// </summary>
public static class SceneLoadUtil
{
    public static void Load(string sceneName)
    {
        if (Application.CanStreamedLevelBeLoaded(sceneName)) { SceneManager.LoadScene(sceneName); return; }
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));
            if (name.StartsWith(sceneName)) { SceneManager.LoadScene(i); return; }
        }
        SceneManager.LoadScene(sceneName); // mantém o erro original do Unity
    }
}

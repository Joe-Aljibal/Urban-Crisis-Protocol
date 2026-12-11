using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Exercises the HUD input handler and real saves in an isolated directory.
[InitializeOnLoad]
public static class CitySaveShortcutCheck
{
    private const string Running = "CitySaveShortcutCheck.Running";
    private static double since;
    static CitySaveShortcutCheck() { EditorApplication.update += Update; }
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/IntegratedCity.unity");
        SessionState.SetBool(Running, true); EditorApplication.EnterPlaymode();
    }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Send(Keyboard keyboard, JackCityUI hud, KeyboardState state)
    {
        InputSystem.QueueStateEvent(keyboard, state); InputSystem.Update();
        typeof(JackCityUI).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
    }
    private static void Update()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying) return;
        if (since == 0) since = EditorApplication.timeSinceStartup;
        if (EditorApplication.timeSinceStartup - since < 5) return;
        Keyboard keyboard = null;
        try
        {
            CitySaveManager.StorageDirectoryOverride = Path.GetFullPath(Path.Combine(".utmp", "save-shortcut-" + Guid.NewGuid().ToString("N")));
            var saves = CitySaveManager.Instance;
            var hud = UnityEngine.Object.FindAnyObjectByType<JackCityUI>();
            Check(saves != null && hud != null, "Save manager and HUD must be available.");
            Check(typeof(JackCityUI).GetField("root", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(hud) != null, "HUD must be initialized.");
            keyboard = InputSystem.AddDevice<Keyboard>();
            Send(keyboard, hud, new KeyboardState(Key.S));
            Check(!saves.HasSave(false), "S alone must not save.");
            Send(keyboard, hud, new KeyboardState(Key.LeftCtrl));
            Check(!saves.HasSave(false), "Control alone must not save.");
            Send(keyboard, hud, new KeyboardState(Key.LeftCtrl, Key.S));
            Check(saves.HasSave(false), "Left Ctrl+S must create a manual save: " + saves.Status);
            string path = Path.Combine(CitySaveManager.StorageDirectoryOverride, "urban-crisis-save.json");
            string firstSave = File.ReadAllText(path); PlayerInfo.Instance.AddMoney(123);
            Send(keyboard, hud, new KeyboardState(Key.LeftCtrl, Key.S));
            Check(File.ReadAllText(path) == firstSave, "Holding Ctrl+S must not repeatedly save.");
            Send(keyboard, hud, new KeyboardState());
            Send(keyboard, hud, new KeyboardState(Key.RightCtrl, Key.S));
            Check(File.ReadAllText(path) != firstSave, "Right Ctrl+S must update the manual save.");
            firstSave = File.ReadAllText(path); PlayerInfo.Instance.AddMoney(123);
            Send(keyboard, hud, new KeyboardState()); Send(keyboard, hud, new KeyboardState(Key.F5));
            Check(File.ReadAllText(path) != firstSave, "F5 must update the manual save.");
            Check(saves.Save(true), "Autosave fixture must be created: " + saves.Status);
            Send(keyboard, hud, new KeyboardState()); Send(keyboard, hud, new KeyboardState(Key.RightShift, Key.F9));
            Check(saves.Loading, "Shift+F9 must start loading the autosave.");
            InputSystem.RemoveDevice(keyboard); CitySaveManager.StorageDirectoryOverride = null;
            SessionState.SetBool(Running, false); Debug.Log("CITY_SAVE_SHORTCUT_CHECK_PASSED"); EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            CitySaveManager.StorageDirectoryOverride = null; SessionState.SetBool(Running, false);
            Debug.LogException(error); EditorApplication.Exit(1);
        }
    }
}

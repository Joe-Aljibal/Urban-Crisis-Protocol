using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Run in a graphics-enabled editor: -executeMethod CityPerformanceCheck.Run
// This is an editor comparison on one machine, not a player-build certification.
[InitializeOnLoad]
public static class CityPerformanceCheck
{
    private const string Running = "CityPerformanceCheck.Running";
    private static bool started;
    static CityPerformanceCheck() => EditorApplication.update += Update;

    public static void Run()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
        {
            Debug.LogError("CITY_PERFORMANCE_CHECK requires graphics; do not use -nographics.");
            EditorApplication.Exit(1);
            return;
        }
        EditorSceneManager.OpenScene("Assets/Scenes/IntegratedCity.unity");
        SessionState.SetBool(Running, true);
        EditorApplication.EnterPlaymode();
    }

    private static void Update()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying || started) return;
        started = true;
        new GameObject("City performance measurement").AddComponent<CityPerformanceProbe>();
    }

    public static void Finished(bool success)
    {
        SessionState.SetBool(Running, false);
        EditorApplication.Exit(success ? 0 : 1);
    }
}

public class CityPerformanceProbe : MonoBehaviour
{
    private readonly List<float> frames = new List<float>();
    private readonly StringBuilder results = new StringBuilder();
    private int quality;
    private int resolutionIndex;
    private int scenario;
    private readonly int[] widths = { 640, 1280 };
    private readonly int[] heights = { 360, 720 };
    private Camera testCamera;
    private RenderTexture renderTarget;
    private bool cameraWasEnabled;
    private bool screenshotTaken;
    private int originalQuality, originalVsync, originalTarget;
    private double phaseStarted;
    private bool sampling;
    private CityFireEvent fire;
    private GameObject target;
    private GameObject explosionEffect;
    private const float WarmupSeconds = 3f;
    private const float SampleSeconds = 6f;

    private void Start()
    {
        originalQuality = QualitySettings.GetQualityLevel();
        originalVsync = QualitySettings.vSyncCount;
        originalTarget = Application.targetFrameRate;
        Application.targetFrameRate = -1;
        results.AppendLine("unity,cpu,gpu,graphics_api,render_resolution,quality,scenario,frames,seconds,average_fps,p95_frame_ms");
        testCamera = Camera.main;
        if (testCamera == null) { Debug.LogError("Performance test requires a main camera."); CityPerformanceCheck.Finished(false); return; }
        cameraWasEnabled = testCamera.enabled;
        testCamera.enabled = false;
        quality = QualitySettings.GetQualityLevel();
        target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        target.name = "Performance fire target";
        var camera = FindAnyObjectByType<TownCameraController>();
        target.transform.position = camera != null ? camera.FocusPosition : Vector3.zero;
        target.transform.localScale = Vector3.one * 4f;
        target.AddComponent<CityStructure>().Configure("Benchmark", Color.white);
        fire = CityFireEvent.Instance;
        var outage = FindAnyObjectByType<CityPowerOutage>();
        var disaster = CityDisasterEvent.Instance;
        if (outage != null) outage.enabled = false;
        if (disaster != null) disaster.enabled = false;
        if (fire != null) fire.enabled = false;
        if (fire == null) { Debug.LogError("Performance test requires CityFireEvent."); CityPerformanceCheck.Finished(false); return; }
        BeginScenario();
    }

    private void BeginScenario()
    {
        QualitySettings.SetQualityLevel(quality, true);
        QualitySettings.vSyncCount = 0;
        if (renderTarget != null) { testCamera.targetTexture = null; renderTarget.Release(); Destroy(renderTarget); }
        renderTarget = new RenderTexture(widths[resolutionIndex], heights[resolutionIndex], 24);
        renderTarget.Create();
        testCamera.targetTexture = renderTarget;
        screenshotTaken = false;
        frames.Clear(); sampling = false;
        if (scenario == 1)
        {
            fire.enabled = true;
            fire.StartFireEvent();
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            typeof(CityFireEvent).GetField("affectedBuilding", flags).SetValue(fire, target.GetComponent<CityStructure>());
            typeof(CityFireEvent).GetField("target", flags).SetValue(fire, null);
            typeof(CityFireEvent).GetField("location", flags).SetValue(fire, target.transform.position);
            typeof(CityFireEvent).GetMethod("StartFire", flags).Invoke(fire, null);
            typeof(CityFireEvent).GetField("timer", flags).SetValue(fire, 15f);
            typeof(CityFireEvent).GetMethod("UpdateFireVisual", flags).Invoke(fire, null);
            fire.enabled = false; // Keep the effect visible without changing the scene during sampling.
        }
        if (scenario == 2)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ara_Scripts/BombeAtomique- Ara/Effects/AtomicExplosionEffect.prefab");
            if (prefab == null) { Debug.LogError("Explosion prefab is missing."); CityPerformanceCheck.Finished(false); return; }
            explosionEffect = Instantiate(prefab, target.transform.position + Vector3.up * 2f, Quaternion.identity);
            var falling = explosionEffect.transform.Find("Falling Effects");
            if (falling != null) falling.gameObject.SetActive(false);
            foreach (var particles in explosionEffect.GetComponentsInChildren<ParticleSystem>())
            {
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = particles.main; main.loop = false;
                var emission = particles.emission; emission.enabled = false;
                particles.Play(); particles.Emit(particles.name == "ExplosionSmoke" ? 35 : 1);
            }
        }
        phaseStarted = Time.realtimeSinceStartupAsDouble;
    }

    private void LateUpdate()
    {
        // Batch mode may skip the game view entirely; submit the camera explicitly.
        if (testCamera != null && renderTarget != null) testCamera.Render();
    }

    private void Update()
    {
        double elapsed = Time.realtimeSinceStartupAsDouble - phaseStarted;
        if (!sampling)
        {
            if (scenario != 0 && resolutionIndex == 1 && !screenshotTaken && elapsed >= 1f)
            {
                screenshotTaken = true;
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = renderTarget;
                var image = new Texture2D(renderTarget.width, renderTarget.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, renderTarget.width, renderTarget.height), 0, 0);
                image.Apply();
                Directory.CreateDirectory(".utmp");
                File.WriteAllBytes(scenario == 1 ? ".utmp/fire-validation.png" : ".utmp/explosion-validation.png", image.EncodeToPNG());
                Destroy(image);
                RenderTexture.active = previous;
                phaseStarted = Time.realtimeSinceStartupAsDouble;
                return;
            }
            if (elapsed < WarmupSeconds) return;
            sampling = true;
            phaseStarted = Time.realtimeSinceStartupAsDouble;
            return;
        }
        if (Time.unscaledDeltaTime > 0f) frames.Add(Time.unscaledDeltaTime * 1000f);
        if (elapsed < SampleSeconds) return;
        if (frames.Count < 2) { Debug.LogError("Insufficient rendered frames for performance measurement."); CityPerformanceCheck.Finished(false); return; }
        frames.Sort();
        float p95 = frames[Mathf.Clamp(Mathf.CeilToInt(frames.Count * .95f) - 1, 0, frames.Count - 1)];
        string[] values = { Application.unityVersion, SystemInfo.processorType, SystemInfo.graphicsDeviceName,
            SystemInfo.graphicsDeviceType.ToString(), widths[resolutionIndex] + "x" + heights[resolutionIndex], QualitySettings.names[quality],
            scenario == 0 ? "idle" : scenario == 1 ? "fire" : "explosion", frames.Count.ToString(), elapsed.ToString("F2", CultureInfo.InvariantCulture),
            (frames.Count / elapsed).ToString("F2", CultureInfo.InvariantCulture), p95.ToString("F2", CultureInfo.InvariantCulture) };
        results.AppendLine(string.Join(",", Array.ConvertAll(values, value => "\"" + value.Replace("\"", "\"\"") + "\"")));
        if (scenario == 1)
        {
            fire.enabled = true;
            typeof(CityFireEvent).GetMethod("FinishFire", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(fire, new object[] { true });
            fire.enabled = false;
            scenario = 2;
        }
        else if (scenario == 2)
        {
            if (explosionEffect != null) Destroy(explosionEffect);
            scenario = 0; resolutionIndex++;
        }
        else scenario = 1;
        if (resolutionIndex < widths.Length) { BeginScenario(); return; }
        Directory.CreateDirectory(".utmp");
        string path = Path.GetFullPath(".utmp/performance-render.csv");
        File.WriteAllText(path, results.ToString(), Encoding.UTF8);
        testCamera.targetTexture = null;
        testCamera.enabled = cameraWasEnabled;
        if (renderTarget != null) { renderTarget.Release(); Destroy(renderTarget); }
        QualitySettings.SetQualityLevel(originalQuality, true);
        QualitySettings.vSyncCount = originalVsync;
        Application.targetFrameRate = originalTarget;
        Debug.Log("CITY_PERFORMANCE_CHECK_PASSED " + path + "\n" + results);
        CityPerformanceCheck.Finished(true);
    }
}

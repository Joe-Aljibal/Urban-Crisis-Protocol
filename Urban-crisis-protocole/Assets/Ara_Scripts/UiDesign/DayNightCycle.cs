using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using System.Collections.Generic;

[RequireComponent(typeof(Light))]
public class DayNightCycle : MonoBehaviour
{
    private const float HoursPerDay = 24f;
    private const float DegreesPerRotation = 360f;
    private const float SunriseHour = 6f;
    private const float SunAngleOffset = 90f;
    private const float FullRotationInRadians = Mathf.PI * 2f;
    private const float DefaultDayDuration = 910f;

    [SerializeField] private float fullDayDuration = DefaultDayDuration;
    // The CEGEP setup uses 15 simulated minutes of daylight and 10 seconds of night.
    [SerializeField, Range(0.001f, 0.999f)] private float daylightFraction = 900f / 910f;
    [SerializeField] private float startingHour = 8f;
    [SerializeField] private float sunYaw = -30f;
    [SerializeField] private float dayIntensity = 1.1f;
    [SerializeField] private float nightIntensity = 0.08f;
    [SerializeField] private float dayAmbientIntensity = 1f;
    [SerializeField] private float nightAmbientIntensity = 0.3f;
    [SerializeField] private float debugTimeJump = 1f;
    [SerializeField] private Color dayColor = new Color(1f, 0.96f, 0.84f);
    [SerializeField] private Color nightColor = new Color(0.25f, 0.35f, 0.55f);
    [SerializeField] private Light[] nightLights = new Light[0];
    [SerializeField, Range(0f, 24f)] private float lightsOnHour = 18f;
    [SerializeField, Range(0f, 24f)] private float lightsOffHour = 6f;

    private Light sun;
    private float currentHour;
    private float cycleProgress;
    private bool? nightLightsEnabled;
    private bool powerAvailable = true;
    private bool speedToggled;
    private readonly HashSet<int> spaceKeysHeld = new();
    public bool SpeedToggled => speedToggled;
    public float DaytimeDuration => fullDayDuration * Mathf.Clamp(daylightFraction, .001f, .999f);
    public float NightDuration => fullDayDuration - DaytimeDuration;
    public bool SpaceHeld { get; private set; }
    public void ToggleSpeed() => speedToggled = !speedToggled;

    public void SetCityPower(bool available)
    {
        powerAvailable = available;
        nightLightsEnabled = null;
        UpdateLighting();
    }

    public float GetCurrentHour()
    {
        return currentHour;
    }
    public void RestoreHour(float hour)
    {
        currentHour = Mathf.Repeat(hour, HoursPerDay);
        cycleProgress = HourToProgress(currentHour);
        UpdateLighting();
    }

    public bool IsNight => lightsOnHour > lightsOffHour
        ? currentHour >= lightsOnHour || currentHour < lightsOffHour
        : currentHour >= lightsOnHour && currentHour < lightsOffHour;

    public void RegisterNightLight(Light cityLight)
    {
        if (cityLight == null) return;
        var lights = new System.Collections.Generic.List<Light>(nightLights);
        if (lights.Contains(cityLight)) return;
        lights.Add(cityLight);
        nightLights = lights.ToArray();
        cityLight.enabled = IsNight && powerAvailable;
    }

    public float GetDebugTimeJump()
    {
        return debugTimeJump;
    }

    private void Awake()
    {
        if (fullDayDuration <= 0f)
        {
            fullDayDuration = DefaultDayDuration;
        }

        sun = GetComponent<Light>();
        currentHour = Mathf.Repeat(startingHour, HoursPerDay);
        cycleProgress = HourToProgress(currentHour);
        RenderSettings.sun = sun;
        UpdateLighting();
    }

    private void OnEnable() => InputSystem.onEvent += OnInputEvent;
    private void OnDisable()
    {
        InputSystem.onEvent -= OnInputEvent;
        spaceKeysHeld.Clear();
    }
    private void OnApplicationFocus(bool focused)
    {
        if (!focused) spaceKeysHeld.Clear();
    }
    private void OnInputEvent(InputEventPtr input, InputDevice device)
    {
        if (!(device is Keyboard keyboard) || (!input.IsA<StateEvent>() && !input.IsA<DeltaStateEvent>())) return;
        if (!keyboard.spaceKey.ReadValueFromEvent(input, out float pressed)) return;
        if (pressed > 0.5f) spaceKeysHeld.Add(device.deviceId);
        else spaceKeysHeld.Remove(device.deviceId);
    }

    private void Update()
    {
        // Space speeds the entire simulation while held; a paused game stays paused.
        bool spaceHeld = spaceKeysHeld.Count > 0;
        foreach (InputDevice device in InputSystem.devices)
            if (device is Keyboard keyboard && keyboard.spaceKey.isPressed) { spaceHeld = true; break; }
        SpaceHeld = spaceHeld;
        SetFastForward(speedToggled || spaceHeld);
        float elapsed = Time.deltaTime;
        cycleProgress = Mathf.Repeat(cycleProgress + elapsed / fullDayDuration, 1f);
        currentHour = ProgressToHour(cycleProgress);
        foreach (CityData city in Cities.cities.Values) city.AdvanceSimulation(elapsed);

        UpdateLighting();
    }

    public void SetFastForward(bool held)
    {
        // ML-Agents training/evaluation owns the time scale; resetting it here would run training at 1x.
        if (AIAgent.ControlsSimulation)
        {
            if (AIAgent.EvaluationTimeScale > 0f && Time.timeScale > 0f) Time.timeScale = AIAgent.EvaluationTimeScale;
            return;
        }
        if (Time.timeScale > 0f) Time.timeScale = held ? 2f : 1f;
    }

    private void OnDestroy()
    {
        if (Time.timeScale > 0f) Time.timeScale = 1f;
    }

    public void AdvanceTime()
    {
        currentHour = Mathf.Repeat(
            currentHour + debugTimeJump,
            HoursPerDay
        );

        cycleProgress = HourToProgress(currentHour);
        UpdateLighting();
    }

    // The displayed clock remains 06:00–18:00 for daylight while its share of
    // real simulation time can be tuned independently in the inspector.
    private float HourToProgress(float hour)
    {
        float day = Mathf.Clamp(daylightFraction, 0.001f, 0.999f);
        float sinceSunrise = Mathf.Repeat(hour - SunriseHour, HoursPerDay);
        return sinceSunrise < 12f ? sinceSunrise / 12f * day
            : day + (sinceSunrise - 12f) / 12f * (1f - day);
    }

    private float ProgressToHour(float progress)
    {
        float day = Mathf.Clamp(daylightFraction, 0.001f, 0.999f);
        float hours = progress < day ? progress / day * 12f
            : 12f + (progress - day) / (1f - day) * 12f;
        return Mathf.Repeat(SunriseHour + hours, HoursPerDay);
    }

    private void UpdateLighting()
    {
        float sunAngle =
            currentHour / HoursPerDay * DegreesPerRotation - SunAngleOffset;
        transform.rotation = Quaternion.Euler(sunAngle, sunYaw, 0f);

        float daylight = Mathf.Sin(
            (currentHour - SunriseHour) / HoursPerDay * FullRotationInRadians
        );

        if (daylight < 0f)
        {
            daylight = 0f;
        }

        daylight = Mathf.SmoothStep(0f, 1f, daylight);
        sun.intensity = Mathf.Lerp(nightIntensity, dayIntensity, daylight);
        sun.color = Color.Lerp(nightColor, dayColor, daylight);
        RenderSettings.ambientIntensity = Mathf.Lerp(
            nightAmbientIntensity,
            dayAmbientIntensity,
            daylight
        );

        bool isNight = IsNight && powerAvailable;
        if (nightLightsEnabled != isNight)
        {
            nightLightsEnabled = isNight;
            foreach (Light cityLight in nightLights)
            {
                if (cityLight != null)
                    cityLight.enabled = isNight;
            }
        }
    }
}

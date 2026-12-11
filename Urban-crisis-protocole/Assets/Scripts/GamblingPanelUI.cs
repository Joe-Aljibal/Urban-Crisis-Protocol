using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Casino slot machine panel: three scrolling reels, a payline, bets, a lever,
// a paytable and win effects. Everything is built from code (no prefab needed).
public class GamblingPanelUI : MonoBehaviour
{
    const float CellHeight = 108f;
    const float SymbolSize = 92f;

    static readonly Color Gold = new Color(1f, 0.8f, 0.25f);
    static readonly Color DarkGold = new Color(0.55f, 0.38f, 0.08f);
    static readonly Color BodyColor = new Color(0.36f, 0.04f, 0.08f);
    static readonly Color BodyFlash = new Color(0.75f, 0.12f, 0.15f);
    static readonly Color DisplayColor = new Color(0.03f, 0.03f, 0.05f);
    static readonly Color LcdGreen = new Color(0.35f, 1f, 0.45f);
    static readonly Color LightOn = new Color(1f, 0.92f, 0.5f);
    static readonly Color LightOff = new Color(0.4f, 0.22f, 0.08f);

    public static bool IsOpen => openPanel != null && openPanel.gameObject.activeInHierarchy;
    static GamblingPanelUI openPanel;

    GambleLogic logic;
    SlotMachineAudio sfx;
    readonly Reel[] reels = new Reel[SlotMachine.ReelCount];
    readonly List<Image> lights = new();
    readonly List<Coin> coins = new();

    Image body;
    RectTransform machine, effectsLayer, betBox, leverKnob, leverStick, paytable;
    TMP_Text balanceText, betText, winText, messageText, footnoteText, bigWinText, autoLabel;
    Button spinButton, betDown, betUp, maxBetButton, autoButton, paytableButton;
    Image autoImage;

    SlotSpinResult pending;      // bet taken, payout not yet credited
    bool busy, autoSpin, skipPresentation, fastLights;
    float heldBalance;           // winnings already credited but still counting up on screen
    float flashUntil;

    struct Coin { public RectTransform Rect; public Vector2 Velocity; public float Spin; }

    public static GamblingPanelUI Create(GambleLogic owner)
    {
        EnsureEventSystem();
        var canvasObject = new GameObject("Gambling Panel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GamblingPanelUI panel = canvasObject.AddComponent<GamblingPanelUI>();
        panel.logic = owner;
        panel.sfx = canvasObject.AddComponent<SlotMachineAudio>();
        panel.Build();
        return panel;
    }

    public void Show()
    {
        gameObject.SetActive(true);
        openPanel = this;
        paytable.gameObject.SetActive(false);
        bigWinText.gameObject.SetActive(false);
        SetMessage("Place your bet and pull the lever!", Color.white);
        RefreshTexts();
    }

    public void Close()
    {
        SettlePending();
        StopAllCoroutines();
        busy = false; autoSpin = false; skipPresentation = false; fastLights = false; heldBalance = 0f;
        ClearCoins();
        ClearHighlights();
        ResetLever();
        SetControlsInteractable(true);
        UpdateAutoButton();
        gameObject.SetActive(false);
    }

    void OnDisable() { if (openPanel == this) openPanel = null; }
    void OnDestroy() { SettlePending(); if (openPanel == this) openPanel = null; }

    // If the panel closes mid-spin the player still gets the outcome they paid for.
    void SettlePending()
    {
        if (pending == null) return;
        SlotSpinResult result = pending;
        pending = null;
        if (logic != null) logic.CompleteSpin(result);
        for (int i = 0; i < reels.Length; i++) reels[i]?.SnapTo(result.Symbols[i]);
    }

    // ------------------------------------------------------------------ spin

    void OnSpinPressed()
    {
        if (paytable.gameObject.activeSelf) paytable.gameObject.SetActive(false);
        if (busy) { skipPresentation = true; return; }
        StartCoroutine(SpinRoutine());
    }

    IEnumerator SpinRoutine()
    {
        if (!logic.TryStartSpin(out SlotSpinResult result))
        {
            autoSpin = false; UpdateAutoButton();
            SetMessage(logic.GetMoney() < GambleLogic.BetSteps[0] ? "You are out of money!" : "Not enough money for this bet.", new Color(1f, 0.45f, 0.4f));
            sfx.Lose();
            StartCoroutine(Shake(betBox));
            yield break;
        }

        busy = true; skipPresentation = false;
        pending = result;
        SetControlsInteractable(false);
        ClearHighlights();
        winText.text = "$0";
        SetMessage("Good luck!", Color.white);
        RefreshTexts();
        sfx.Lever();
        StartCoroutine(PullLever());

        float time = 0f;
        float[] stopAt = { 0.95f, 1.35f, 1.75f };
        var started = new bool[reels.Length];
        var stopRequested = new bool[reels.Length];

        while (true)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            time += dt;
            for (int i = 0; i < reels.Length; i++)
            {
                if (!started[i] && time >= 0.08f * i) { reels[i].StartSpin(); started[i] = true; }
                if (started[i] && !stopRequested[i] && time >= stopAt[i])
                {
                    reels[i].RequestStop(result.Symbols[i]);
                    stopRequested[i] = true;
                    // Suspense: when the first two reels match, the last reel spins longer.
                    if (i == 1 && result.Symbols[0] == result.Symbols[1])
                    {
                        stopAt[2] = time + 1.7f;
                        fastLights = true;
                        SetMessage("Come on...", Gold);
                    }
                }
                reels[i].Update(dt);
            }

            bool allStopped = true;
            for (int i = 0; i < reels.Length; i++) allStopped &= stopRequested[i] && reels[i].IsIdle;
            if (allStopped) break;
            yield return null;
        }

        fastLights = false;
        pending = null;
        int payout = logic.CompleteSpin(result);
        yield return Present(result, payout);

        busy = false;
        SetControlsInteractable(true);
        RefreshTexts();

        if (autoSpin)
        {
            yield return new WaitForSecondsRealtime(0.5f);
            if (autoSpin && !busy && gameObject.activeInHierarchy) StartCoroutine(SpinRoutine());
        }
    }

    IEnumerator Present(SlotSpinResult result, int payout)
    {
        if (!result.IsWin)
        {
            SetMessage("No luck this time. Spin again!", new Color(0.85f, 0.85f, 0.9f));
            sfx.Lose();
            yield break;
        }

        for (int i = 0; i < reels.Length; i++) reels[i].Highlighted = result.WinningReels[i];
        sfx.Win(result);
        SetMessage($"{result.Combination.ToUpperInvariant()}  x{result.Multiplier}", Gold);

        if (result.IsJackpot) { ShowBigText("JACKPOT!"); SpawnCoins(70); flashUntil = Time.unscaledTime + 2.5f; }
        else if (result.IsBigWin) { ShowBigText("BIG WIN!"); SpawnCoins(30); flashUntil = Time.unscaledTime + 1.2f; }

        fastLights = true;
        heldBalance = payout;
        float duration = Mathf.Clamp(0.5f + result.Multiplier * 0.02f, 0.6f, 3f);
        float elapsed = 0f, nextCoin = 0f;
        while (elapsed < duration && !skipPresentation)
        {
            elapsed += Time.unscaledDeltaTime;
            float shown = Mathf.Lerp(0f, payout, Mathf.Clamp01(elapsed / duration));
            heldBalance = payout - shown;
            winText.text = Money(shown);
            if (elapsed >= nextCoin) { sfx.Coin(); nextCoin = elapsed + 0.09f; }
            yield return null;
        }
        heldBalance = 0f;
        winText.text = Money(payout);
        RefreshTexts();

        float hold = skipPresentation ? 0f : 0.6f;
        skipPresentation = false;
        yield return new WaitForSecondsRealtime(hold);
        fastLights = false;
    }

    // ------------------------------------------------------------------ per-frame visuals

    void Update()
    {
        float t = Time.unscaledTime;
        balanceText.text = Money(logic.GetMoney() - heldBalance);

        // Marquee lights: chase pattern, everything blinks while winning.
        for (int i = 0; i < lights.Count; i++)
        {
            bool on = fastLights ? Mathf.FloorToInt(t * 12f) % 2 == i % 2 : (i + Mathf.FloorToInt(t * 5f)) % 3 == 0;
            lights[i].color = on ? LightOn : LightOff;
        }

        body.color = t < flashUntil ? Color.Lerp(BodyColor, BodyFlash, Mathf.PingPong(t * 8f, 1f)) : BodyColor;

        foreach (Reel reel in reels)
        {
            if (reel.IsIdle) reel.Update(Time.unscaledDeltaTime); // keeps the win pulse animating
            reel.Glow.color = reel.Highlighted ? new Color(Gold.r, Gold.g, Gold.b, 0.35f + 0.25f * Mathf.Sin(t * 9f)) : Color.clear;
        }

        UpdateCoins(Mathf.Min(Time.unscaledDeltaTime, 0.05f));

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            OnSpinPressed();
    }

    // ------------------------------------------------------------------ controls

    void ChangeBet(int direction)
    {
        if (busy) return;
        sfx.Click();
        int before = logic.BetIndex;
        logic.ChangeBet(direction);
        if (direction > 0 && logic.BetIndex == before && logic.MaxBetIndex < GambleLogic.BetSteps.Length - 1)
            SetMessage("Build more casinos to unlock higher bets.", Gold);
        RefreshTexts();
    }

    void MaxBet()
    {
        if (busy) return;
        sfx.Click();
        logic.SetMaxBet();
        RefreshTexts();
    }

    void ToggleAuto()
    {
        sfx.Click();
        autoSpin = !autoSpin;
        UpdateAutoButton();
        if (autoSpin && !busy) StartCoroutine(SpinRoutine());
    }

    void TogglePaytable()
    {
        sfx.Click();
        paytable.gameObject.SetActive(!paytable.gameObject.activeSelf);
    }

    void UpdateAutoButton()
    {
        if (autoImage == null) return;
        autoImage.color = autoSpin ? new Color(0.95f, 0.55f, 0.1f) : new Color(0.25f, 0.25f, 0.32f);
        autoLabel.text = autoSpin ? "AUTO: ON" : "AUTO";
    }

    void SetControlsInteractable(bool value)
    {
        betDown.interactable = value;
        betUp.interactable = value;
        maxBetButton.interactable = value;
        paytableButton.interactable = value;
    }

    void RefreshTexts()
    {
        betText.text = Money(logic.CurrentBet);
        footnoteText.text = $"Casinos owned: {logic.OwnedCasinos}   |   Max bet: {Money(logic.MaxBet)}   |   Press Enter to spin";
    }

    void SetMessage(string text, Color color) { messageText.text = text; messageText.color = color; }

    static string Money(float amount) => "$" + Mathf.FloorToInt(amount).ToString("N0", CultureInfo.InvariantCulture);

    // ------------------------------------------------------------------ effects

    IEnumerator PullLever()
    {
        const float top = 205f, bottom = -150f;
        float t = 0f;
        while (t < 0.18f) { t += Time.unscaledDeltaTime; SetLever(Mathf.Lerp(top, bottom, EaseIn(t / 0.18f))); yield return null; }
        t = 0f;
        while (t < 0.45f) { t += Time.unscaledDeltaTime; SetLever(Mathf.Lerp(bottom, top, EaseOutBack(t / 0.45f))); yield return null; }
        SetLever(top);
    }

    void ResetLever() => SetLever(205f);

    void SetLever(float knobHeight)
    {
        leverKnob.anchoredPosition = new Vector2(0f, knobHeight);
        leverStick.sizeDelta = new Vector2(14f, Mathf.Abs(knobHeight));
        leverStick.localScale = new Vector3(1f, knobHeight >= 0f ? 1f : -1f, 1f);
        float squash = 1f - 0.3f * Mathf.Clamp01(1f - Mathf.Abs(knobHeight) / 205f);
        leverKnob.localScale = new Vector3(1f, squash, 1f); // knob looks foreshortened when it swings towards the player
    }

    IEnumerator Shake(RectTransform target)
    {
        Vector2 origin = target.anchoredPosition;
        for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
        {
            target.anchoredPosition = origin + new Vector2(Mathf.Sin(t * 70f) * 8f * (1f - t / 0.3f), 0f);
            yield return null;
        }
        target.anchoredPosition = origin;
    }

    void ShowBigText(string text)
    {
        bigWinText.text = text;
        StartCoroutine(PopText());
    }

    IEnumerator PopText()
    {
        RectTransform rect = bigWinText.rectTransform;
        bigWinText.gameObject.SetActive(true);
        for (float t = 0f; t < 2.4f; t += Time.unscaledDeltaTime)
        {
            float scale = t < 0.35f ? EaseOutBack(t / 0.35f) : 1f + 0.05f * Mathf.Sin(t * 10f);
            rect.localScale = Vector3.one * scale;
            Color c = Color.Lerp(Gold, Color.white, Mathf.PingPong(t * 4f, 1f));
            c.a = t > 2f ? 1f - (t - 2f) / 0.4f : 1f;
            bigWinText.color = c;
            yield return null;
        }
        bigWinText.gameObject.SetActive(false);
    }

    void SpawnCoins(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Image coin = NewImage("Coin", effectsLayer, new Vector2(UnityEngine.Random.Range(-380f, 380f), UnityEngine.Random.Range(380f, 700f)),
                Vector2.one * UnityEngine.Random.Range(22f, 36f), Gold, SlotSymbolArt.Circle);
            var inner = NewImage("Shine", coin.transform, Vector2.zero, coin.rectTransform.sizeDelta * 0.6f, new Color(1f, 0.95f, 0.6f), SlotSymbolArt.Circle);
            inner.raycastTarget = false;
            coins.Add(new Coin { Rect = coin.rectTransform, Velocity = new Vector2(UnityEngine.Random.Range(-60f, 60f), UnityEngine.Random.Range(-200f, 0f)), Spin = UnityEngine.Random.Range(4f, 12f) });
        }
    }

    void UpdateCoins(float dt)
    {
        for (int i = coins.Count - 1; i >= 0; i--)
        {
            Coin c = coins[i];
            c.Velocity.y -= 1400f * dt;
            c.Rect.anchoredPosition += c.Velocity * dt;
            c.Rect.localScale = new Vector3(Mathf.Abs(Mathf.Cos(Time.unscaledTime * c.Spin)), 1f, 1f); // flipping coin
            coins[i] = c;
            if (c.Rect.anchoredPosition.y < -650f) { Destroy(c.Rect.gameObject); coins.RemoveAt(i); }
        }
    }

    void ClearCoins()
    {
        foreach (Coin c in coins) if (c.Rect != null) Destroy(c.Rect.gameObject);
        coins.Clear();
        if (bigWinText != null) bigWinText.gameObject.SetActive(false);
        flashUntil = 0f;
    }

    void ClearHighlights() { foreach (Reel reel in reels) if (reel != null) reel.Highlighted = false; }

    static float EaseIn(float t) { t = Mathf.Clamp01(t); return t * t; }
    static float EaseOutBack(float t)
    {
        t = Mathf.Clamp01(t);
        const float s = 1.70158f;
        float u = t - 1f;
        return 1f + (s + 1f) * u * u * u + s * u * u;
    }

    // ------------------------------------------------------------------ layout

    void Build()
    {
        // Dark backdrop: blocks clicks to the city while the casino is open.
        RectTransform backdrop = NewRect("Backdrop", transform, Vector2.zero, Vector2.zero);
        backdrop.anchorMin = Vector2.zero; backdrop.anchorMax = Vector2.one;
        backdrop.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

        machine = NewRect("Panel", transform, new Vector2(-30f, 0f), new Vector2(820f, 720f));
        NewImage("Gold Frame", machine, Vector2.zero, new Vector2(820f, 720f), Gold, SlotSymbolArt.Rounded);
        body = NewImage("Body", machine, Vector2.zero, new Vector2(800f, 700f), BodyColor, SlotSymbolArt.Rounded);

        BuildMarquee();
        BuildReels();
        BuildDisplays();
        BuildControls();
        BuildLever();
        BuildPaytable();

        var close = NewButton("Close Casino Button", machine, new Vector2(382f, 332f), new Vector2(48f, 48f), new Color(0.75f, 0.12f, 0.12f), "X", 28f, Close);
        close.transform.SetAsLastSibling();

        effectsLayer = NewRect("Effects", machine, Vector2.zero, new Vector2(820f, 720f));
        bigWinText = NewText("Big Win Text", effectsLayer, new Vector2(0f, 95f), new Vector2(800f, 160f), 110f, Gold, "", true);
        bigWinText.gameObject.SetActive(false);

        UpdateAutoButton();
        ResetLever();
    }

    void BuildMarquee()
    {
        RectTransform marquee = NewImage("Marquee", machine, new Vector2(0f, 300f), new Vector2(700f, 86f), DisplayColor, SlotSymbolArt.Rounded).rectTransform;
        NewImage("Marquee Trim", marquee, Vector2.zero, new Vector2(684f, 70f), new Color(0.15f, 0.02f, 0.05f), SlotSymbolArt.Rounded);
        NewText("Title", marquee, new Vector2(0f, -2f), new Vector2(560f, 70f), 50f, Gold, "LUCKY SEVENS", true);
        for (int i = 0; i < 18; i++)
        {
            float x = -330f + i * (660f / 17f);
            lights.Add(NewImage("Light", marquee, new Vector2(x, 36f), new Vector2(12f, 12f), LightOff, SlotSymbolArt.Circle));
            lights.Add(NewImage("Light", marquee, new Vector2(x, -36f), new Vector2(12f, 12f), LightOff, SlotSymbolArt.Circle));
        }
    }

    void BuildReels()
    {
        const float y = 92f;
        RectTransform housing = NewImage("Reel Housing", machine, new Vector2(0f, y), new Vector2(640f, 360f), DarkGold, SlotSymbolArt.Rounded).rectTransform;
        NewImage("Reel Housing Inner", housing, Vector2.zero, new Vector2(624f, 344f), new Color(0.08f, 0.02f, 0.03f), SlotSymbolArt.Rounded);

        for (int i = 0; i < reels.Length; i++)
        {
            RectTransform window = NewImage($"Reel {i + 1}", housing, new Vector2((i - 1) * 200f, 0f), new Vector2(184f, 324f), new Color(0.97f, 0.95f, 0.88f)).rectTransform;
            window.gameObject.AddComponent<RectMask2D>();
            Image glow = NewImage("Win Glow", window, Vector2.zero, new Vector2(184f, CellHeight), Color.clear);
            reels[i] = new Reel(window, glow, () => sfx.Tick(), () => sfx.ReelStop());

            // Curved drum shading over the symbols.
            Image topShade = NewImage("Shade Top", window, new Vector2(0f, 117f), new Vector2(184f, 90f), new Color(0f, 0f, 0f, 0.55f), SlotSymbolArt.VerticalFade);
            topShade.rectTransform.localScale = new Vector3(1f, -1f, 1f);
            NewImage("Shade Bottom", window, new Vector2(0f, -117f), new Vector2(184f, 90f), new Color(0f, 0f, 0f, 0.55f), SlotSymbolArt.VerticalFade);
        }

        // Payline across the middle row.
        NewImage("Payline", housing, Vector2.zero, new Vector2(624f, 4f), new Color(0.95f, 0.15f, 0.15f, 0.85f));
        for (int side = -1; side <= 1; side += 2)
        {
            Image arrow = NewImage("Payline Arrow", housing, new Vector2(side * 318f, 0f), new Vector2(20f, 20f), new Color(0.95f, 0.15f, 0.15f));
            arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }
    }

    void BuildDisplays()
    {
        messageText = NewText("Message", machine, new Vector2(0f, -114f), new Vector2(720f, 40f), 26f, Color.white, "", true);

        balanceText = BuildDisplay("Balance", "BALANCE", new Vector2(-235f, -178f), new Vector2(240f, 70f));
        winText = BuildDisplay("Win", "WIN", new Vector2(235f, -178f), new Vector2(240f, 70f));
        winText.text = "$0";
        betText = BuildDisplay("Bet", "BET", new Vector2(0f, -178f), new Vector2(124f, 70f));
        betBox = (RectTransform)betText.transform.parent;

        betDown = NewButton("Bet Down", machine, new Vector2(-82f, -178f), new Vector2(40f, 54f), new Color(0.25f, 0.25f, 0.32f), "-", 32f, () => ChangeBet(-1));
        betUp = NewButton("Bet Up", machine, new Vector2(82f, -178f), new Vector2(40f, 54f), new Color(0.25f, 0.25f, 0.32f), "+", 32f, () => ChangeBet(1));
    }

    TMP_Text BuildDisplay(string name, string caption, Vector2 position, Vector2 size)
    {
        RectTransform box = NewImage(name + " Display", machine, position, size, DarkGold, SlotSymbolArt.Rounded).rectTransform;
        NewImage("Screen", box, Vector2.zero, size - new Vector2(8f, 8f), DisplayColor, SlotSymbolArt.Rounded);
        NewText("Caption", box, new Vector2(0f, 20f), new Vector2(size.x - 16f, 20f), 15f, new Color(0.75f, 0.75f, 0.8f), caption, true);
        return NewText("Value", box, new Vector2(0f, -8f), new Vector2(size.x - 16f, 40f), 30f, LcdGreen, "", true);
    }

    void BuildControls()
    {
        const float y = -272f;
        paytableButton = NewButton("Paytable Button", machine, new Vector2(-285f, y), new Vector2(170f, 64f), new Color(0.2f, 0.35f, 0.6f), "PAYTABLE", 22f, TogglePaytable);
        autoButton = NewButton("Auto Button", machine, new Vector2(-110f, y), new Vector2(150f, 64f), new Color(0.25f, 0.25f, 0.32f), "AUTO", 22f, ToggleAuto);
        autoImage = autoButton.GetComponent<Image>();
        autoLabel = autoButton.GetComponentInChildren<TMP_Text>();
        maxBetButton = NewButton("Max Bet Button", machine, new Vector2(55f, y), new Vector2(150f, 64f), new Color(0.5f, 0.2f, 0.55f), "MAX BET", 22f, MaxBet);
        spinButton = NewButton("Spin Button", machine, new Vector2(255f, y), new Vector2(220f, 84f), new Color(0.1f, 0.65f, 0.25f), "SPIN", 40f, OnSpinPressed);

        footnoteText = NewText("Footnote", machine, new Vector2(0f, -330f), new Vector2(760f, 26f), 16f, new Color(0.85f, 0.75f, 0.7f));
    }

    void BuildLever()
    {
        RectTransform lever = NewRect("Lever", machine, new Vector2(448f, 92f), Vector2.zero);
        NewImage("Lever Mount", lever, new Vector2(-14f, 0f), new Vector2(40f, 120f), DarkGold, SlotSymbolArt.Rounded);
        NewImage("Lever Hub", lever, Vector2.zero, new Vector2(34f, 34f), new Color(0.3f, 0.3f, 0.35f), SlotSymbolArt.Circle);

        leverStick = NewImage("Lever Stick", lever, Vector2.zero, new Vector2(14f, 205f), new Color(0.78f, 0.78f, 0.82f)).rectTransform;
        leverStick.pivot = new Vector2(0.5f, 0f);
        leverStick.anchoredPosition = Vector2.zero;
        AddButton(leverStick.gameObject, leverStick.GetComponent<Image>(), OnSpinPressed);

        Image knob = NewImage("Lever Knob", lever, new Vector2(0f, 205f), new Vector2(58f, 58f), new Color(0.85f, 0.08f, 0.1f), SlotSymbolArt.Circle);
        NewImage("Knob Shine", knob.transform, new Vector2(-9f, 9f), new Vector2(18f, 18f), new Color(1f, 1f, 1f, 0.6f), SlotSymbolArt.Circle);
        leverKnob = knob.rectTransform;
        AddButton(knob.gameObject, knob, OnSpinPressed);
    }

    void BuildPaytable()
    {
        paytable = NewImage("Paytable", machine, new Vector2(0f, 20f), new Vector2(700f, 600f), DarkGold, SlotSymbolArt.Rounded).rectTransform;
        NewImage("Paytable Inner", paytable, Vector2.zero, new Vector2(688f, 588f), new Color(0.06f, 0.03f, 0.05f, 0.98f), SlotSymbolArt.Rounded);
        NewText("Paytable Title", paytable, new Vector2(0f, 262f), new Vector2(600f, 44f), 34f, Gold, "PAYTABLE", true);

        float y = 205f;
        foreach (SlotPayline line in SlotMachine.Paytable)
        {
            for (int i = 0; i < 3; i++)
            {
                bool shown = i < line.Count;
                Image icon = NewImage("Icon", paytable, new Vector2(-260f + i * 54f, y), new Vector2(46f, 46f), shown ? Color.white : Color.clear, SlotSymbolArt.Get(line.Symbol));
                icon.preserveAspect = true;
            }
            string label = line.Count == 3 ? line.Name : line.Name + " (anywhere)";
            TMP_Text name = NewText("Name", paytable, new Vector2(30f, y), new Vector2(300f, 40f), 22f, Color.white, label);
            name.alignment = TextAlignmentOptions.Left;
            TMP_Text pay = NewText("Pay", paytable, new Vector2(250f, y), new Vector2(120f, 40f), 26f, line.Multiplier >= SlotMachine.JackpotMultiplier ? Gold : LcdGreen, "x" + line.Multiplier, true);
            pay.alignment = TextAlignmentOptions.Right;
            y -= 50f;
        }

        NewText("Paytable Note", paytable, new Vector2(0f, -248f), new Vector2(640f, 30f), 16f, new Color(0.8f, 0.8f, 0.85f),
            $"Payout = bet x multiplier.   Return to player: {SlotMachine.ReturnToPlayer() * 100:0.0}%   |   Win chance: {SlotMachine.HitRate() * 100:0}%");
        NewButton("Paytable Back", paytable, new Vector2(0f, -273f), new Vector2(160f, 40f), new Color(0.2f, 0.35f, 0.6f), "BACK", 20f, TogglePaytable);
        paytable.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ UI helpers

    static RectTransform NewRect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var child = new GameObject(name, typeof(RectTransform));
        child.transform.SetParent(parent, false);
        var rect = child.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    static Image NewImage(string name, Transform parent, Vector2 position, Vector2 size, Color color, Sprite sprite = null)
    {
        Image image = NewRect(name, parent, position, size).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static TMP_Text NewText(string name, Transform parent, Vector2 position, Vector2 size, float fontSize, Color color, string value = "", bool bold = false)
    {
        TMP_Text text = NewRect(name, parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        if (text.fontSharedMaterial != null)
        {
            text.fontMaterial = new Material(text.fontSharedMaterial);
            text.fontMaterial.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
        }
        text.fontSize = fontSize;
        text.enableAutoSizing = true;
        text.fontSizeMin = fontSize * 0.5f;
        text.fontSizeMax = fontSize;
        text.color = color;
        text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.text = value;
        return text;
    }

    static Button NewButton(string name, Transform parent, Vector2 position, Vector2 size, Color color, string label, float fontSize, UnityAction onClick)
    {
        Image image = NewImage(name, parent, position, size, color, SlotSymbolArt.Rounded);
        Button button = AddButton(image.gameObject, image, onClick);
        NewText("Label", image.transform, Vector2.zero, size - new Vector2(8f, 6f), fontSize, Color.white, label, true);
        return button;
    }

    static Button AddButton(GameObject target, Image graphic, UnityAction onClick)
    {
        graphic.raycastTarget = true;
        Button button = target.AddComponent<Button>();
        button.targetGraphic = graphic;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f);
        colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);
        colors.colorMultiplier = 1.3f;
        button.colors = colors;
        button.onClick.AddListener(onClick);
        return button;
    }

    static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        eventSystem.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    // ------------------------------------------------------------------ reel

    // One scrolling reel. Symbol k of an endless virtual strip is drawn at y = (k - position) * CellHeight,
    // so increasing position scrolls the strip downwards. Stopping eases onto a chosen index whose
    // symbol is set to the pre-drawn result, then bounces slightly back onto the payline.
    sealed class Reel
    {
        const int PooledCells = 5;
        const float MaxSpeed = 20f;          // cells per second
        const float Acceleration = 70f;
        const float WindUpTime = 0.14f;
        const float Overshoot = 0.16f;
        const float SettleTime = 0.16f;

        enum State { Idle, WindUp, Spinning, Stopping, Settling }

        public readonly Image Glow;
        public bool Highlighted;
        public bool IsIdle => state == State.Idle;

        readonly RectTransform[] cells = new RectTransform[PooledCells];
        readonly Image[] images = new Image[PooledCells];
        readonly Dictionary<int, SlotSymbol> strip = new();
        readonly Action onTick, onLand;
        State state = State.Idle;
        float position, velocity, timer, from, to;
        float duration;
        int target, lastIndex;

        public Reel(RectTransform window, Image glow, Action onTick, Action onLand)
        {
            Glow = glow;
            this.onTick = onTick;
            this.onLand = onLand;
            for (int i = 0; i < PooledCells; i++)
            {
                images[i] = NewImage("Symbol", window, Vector2.zero, new Vector2(SymbolSize, SymbolSize), Color.white);
                images[i].preserveAspect = true;
                cells[i] = images[i].rectTransform;
            }
            Layout();
        }

        SlotSymbol SymbolAt(int k)
        {
            if (!strip.TryGetValue(k, out SlotSymbol symbol)) strip[k] = symbol = SlotMachine.RandomSymbol();
            return symbol;
        }

        public void StartSpin()
        {
            Highlighted = false;
            state = State.WindUp;
            timer = 0f; from = position; velocity = 0f;
        }

        public void RequestStop(SlotSymbol symbol)
        {
            float speed = Mathf.Max(velocity, 6f);
            target = Mathf.FloorToInt(position) + 4; // never on screen yet, so it can be replaced safely
            strip[target] = symbol;
            from = position;
            to = target + Overshoot;
            duration = 3f * (to - from) / speed;  // ease-out cubic starting at the current speed
            timer = 0f;
            state = State.Stopping;
        }

        public void SnapTo(SlotSymbol symbol)
        {
            strip.Clear();
            strip[0] = symbol;
            position = 0f; velocity = 0f; lastIndex = 0;
            state = State.Idle;
            Layout();
        }

        public void Update(float dt)
        {
            switch (state)
            {
                case State.WindUp:
                    timer += dt;
                    position = from - 0.22f * Mathf.Sin(Mathf.Clamp01(timer / WindUpTime) * Mathf.PI * 0.5f);
                    if (timer >= WindUpTime) state = State.Spinning;
                    break;
                case State.Spinning:
                    velocity = Mathf.MoveTowards(velocity, MaxSpeed, Acceleration * dt);
                    position += velocity * dt;
                    break;
                case State.Stopping:
                    timer += dt;
                    float u = Mathf.Clamp01(timer / duration);
                    float inv = 1f - u;
                    position = Mathf.Lerp(from, to, 1f - inv * inv * inv);
                    velocity = 3f * (to - from) / duration * inv * inv;
                    if (u >= 1f) { state = State.Settling; timer = 0f; velocity = 0f; onLand?.Invoke(); }
                    break;
                case State.Settling:
                    timer += dt;
                    float s = Mathf.Clamp01(timer / SettleTime);
                    position = Mathf.Lerp(to, target, s * s * (3f - 2f * s));
                    if (s >= 1f) { position = target; Rebase(); state = State.Idle; }
                    break;
            }

            int index = Mathf.FloorToInt(position);
            if (index != lastIndex && (state == State.Spinning || state == State.Stopping)) onTick?.Invoke();
            lastIndex = index;
            Layout();
        }

        // Keep numbers small: shift the strip so the payline symbol is index 0.
        void Rebase()
        {
            var shifted = new Dictionary<int, SlotSymbol>();
            foreach (var pair in strip)
                if (Mathf.Abs(pair.Key - target) <= 3) shifted[pair.Key - target] = pair.Value;
            strip.Clear();
            foreach (var pair in shifted) strip[pair.Key] = pair.Value;
            position = 0f; lastIndex = 0;
        }

        void Layout()
        {
            int baseIndex = Mathf.FloorToInt(position);
            float blur = Mathf.Clamp01((velocity - 5f) / 15f);
            float pulse = 1f + 0.1f * Mathf.Sin(Time.unscaledTime * 10f);
            for (int i = 0; i < PooledCells; i++)
            {
                int k = baseIndex - 2 + i;
                cells[i].anchoredPosition = new Vector2(0f, (k - position) * CellHeight);
                images[i].sprite = SlotSymbolArt.Get(SymbolAt(k));
                images[i].color = new Color(1f, 1f, 1f, 1f - 0.35f * blur);
                bool onPayline = state == State.Idle && k == 0;
                float scale = Highlighted && onPayline ? pulse : 1f;
                cells[i].localScale = new Vector3(scale * (1f - 0.08f * blur), scale * (1f + 0.3f * blur), 1f);
            }
        }
    }
}

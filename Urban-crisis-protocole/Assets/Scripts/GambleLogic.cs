using UnityEngine;

// Money side of the casino slot machine: bets, spins and payouts for the player city.
public class GambleLogic : MonoBehaviour
{
    public static readonly int[] BetSteps = { 10, 25, 50, 100, 250, 500, 1000, 2500, 5000, 10000 };
    // Bets up to 500 are always available; each casino building the player owns unlocks the next step.
    public const int BaseMaxBetIndex = 5;

    private GamblingPanelUI panel;
    private int betIndex = 2;

    private static PlayerInfo Player => PlayerInfo.Instance;

    public int CurrentBet => BetSteps[betIndex];
    public int BetIndex => betIndex;
    public float GetMoney() => Player.GetMoney;

    public int OwnedCasinos
    {
        get
        {
            int count = 0;
            foreach (GambleBuilding building in FindObjectsByType<GambleBuilding>())
                if (building.IsOwnedBy(Player)) count++;
            return count;
        }
    }

    public int MaxBetIndex => Mathf.Min(BetSteps.Length - 1, BaseMaxBetIndex + OwnedCasinos);
    public int MaxBet => BetSteps[MaxBetIndex];

    public void OpenPanel()
    {
        if (panel == null)
            panel = GamblingPanelUI.Create(this);

        betIndex = Mathf.Clamp(betIndex, 0, MaxBetIndex);
        panel.Show();
    }

    public void ChangeBet(int direction)
    {
        betIndex = Mathf.Clamp(betIndex + direction, 0, MaxBetIndex);
    }

    // Highest unlocked bet the player can afford (or the lowest bet when broke).
    public void SetMaxBet()
    {
        int max = MaxBetIndex;
        betIndex = 0;
        for (int i = max; i >= 0; i--)
            if (BetSteps[i] <= GetMoney()) { betIndex = i; break; }
    }

    public bool CanAffordSpin => GetMoney() >= CurrentBet;

    // Takes the bet and draws the outcome. The reels only animate towards this result.
    public bool TryStartSpin(out SlotSpinResult result)
    {
        result = null;
        betIndex = Mathf.Clamp(betIndex, 0, MaxBetIndex);
        if (!Player.TrySpend(CurrentBet)) return false;
        result = SlotMachine.Spin(CurrentBet);
        return true;
    }

    // Pays the winnings once the reels have stopped.
    public int CompleteSpin(SlotSpinResult result)
    {
        if (result == null || !result.IsWin) return 0;
        Player.AddMoney(result.Payout);
        return result.Payout;
    }
}

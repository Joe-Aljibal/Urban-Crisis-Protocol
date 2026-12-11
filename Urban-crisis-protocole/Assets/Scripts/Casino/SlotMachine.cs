using System;
using System.Collections.Generic;

// Pure slot machine rules: symbols, reel weights, paytable and spin evaluation.
// No Unity dependency so the odds can be checked headlessly.
public enum SlotSymbol { Cherry, Lemon, Bell, Star, Bar, Diamond, Seven }

public readonly struct SlotPayline
{
    public readonly string Name;
    public readonly SlotSymbol Symbol;
    public readonly int Count;      // 3 = three of a kind on the payline, 2 = exactly two anywhere on the payline
    public readonly int Multiplier; // total paid back = bet * Multiplier

    public SlotPayline(string name, SlotSymbol symbol, int count, int multiplier)
    {
        Name = name; Symbol = symbol; Count = count; Multiplier = multiplier;
    }
}

public sealed class SlotSpinResult
{
    public SlotSymbol[] Symbols { get; }
    public int Bet { get; }
    public int Multiplier { get; }
    public string Combination { get; }
    public bool[] WinningReels { get; }
    public int Payout => Bet * Multiplier;
    public bool IsWin => Multiplier > 0;
    public bool IsJackpot => Multiplier >= SlotMachine.JackpotMultiplier;
    public bool IsBigWin => Multiplier >= 20;

    public SlotSpinResult(SlotSymbol[] symbols, int bet, int multiplier, string combination, bool[] winningReels)
    {
        Symbols = symbols; Bet = bet; Multiplier = multiplier; Combination = combination; WinningReels = winningReels;
    }
}

public static class SlotMachine
{
    public const int ReelCount = 3;
    public const int JackpotMultiplier = 500;

    public static readonly SlotSymbol[] AllSymbols = (SlotSymbol[])Enum.GetValues(typeof(SlotSymbol));

    // Weight of each symbol on every reel (index = SlotSymbol). Rare symbols pay more.
    static readonly int[] Weights = { 8, 7, 5, 4, 3, 2, 1 };
    static readonly int TotalWeight = Sum(Weights);

    public static readonly SlotPayline[] Paytable =
    {
        new SlotPayline("Triple Seven", SlotSymbol.Seven, 3, JackpotMultiplier),
        new SlotPayline("Triple Diamond", SlotSymbol.Diamond, 3, 100),
        new SlotPayline("Triple Bar", SlotSymbol.Bar, 3, 50),
        new SlotPayline("Triple Star", SlotSymbol.Star, 3, 30),
        new SlotPayline("Triple Bell", SlotSymbol.Bell, 3, 20),
        new SlotPayline("Triple Lemon", SlotSymbol.Lemon, 3, 12),
        new SlotPayline("Triple Cherry", SlotSymbol.Cherry, 3, 10),
        new SlotPayline("Two Sevens", SlotSymbol.Seven, 2, 5),
        new SlotPayline("Two Cherries", SlotSymbol.Cherry, 2, 2),
    };

    static readonly Random SharedRandom = new Random();

    public static double SymbolProbability(SlotSymbol symbol) => Weights[(int)symbol] / (double)TotalWeight;

    public static SlotSymbol RandomSymbol(Random random = null)
    {
        int roll = (random ?? SharedRandom).Next(TotalWeight);
        for (int i = 0; i < Weights.Length; i++)
        {
            roll -= Weights[i];
            if (roll < 0) return (SlotSymbol)i;
        }
        return SlotSymbol.Cherry;
    }

    public static SlotSpinResult Spin(int bet, Random random = null)
    {
        var symbols = new SlotSymbol[ReelCount];
        for (int i = 0; i < ReelCount; i++) symbols[i] = RandomSymbol(random);
        return Evaluate(symbols, bet);
    }

    public static SlotSpinResult Evaluate(SlotSymbol[] symbols, int bet)
    {
        var winning = new bool[symbols.Length];
        foreach (SlotPayline line in Paytable)
        {
            int count = 0;
            foreach (SlotSymbol s in symbols) if (s == line.Symbol) count++;
            if (count != line.Count) continue;
            for (int i = 0; i < symbols.Length; i++) winning[i] = symbols[i] == line.Symbol;
            return new SlotSpinResult(symbols, bet, line.Multiplier, line.Name, winning);
        }
        return new SlotSpinResult(symbols, bet, 0, "", winning);
    }

    // Exact theoretical return to player (1.0 = 100%), computed over every reel combination.
    public static double ReturnToPlayer()
    {
        double total = 0;
        foreach (SlotSymbol a in AllSymbols)
        foreach (SlotSymbol b in AllSymbols)
        foreach (SlotSymbol c in AllSymbols)
        {
            double p = SymbolProbability(a) * SymbolProbability(b) * SymbolProbability(c);
            total += p * Evaluate(new[] { a, b, c }, 1).Multiplier;
        }
        return total;
    }

    // Probability that a spin pays anything.
    public static double HitRate()
    {
        double total = 0;
        foreach (SlotSymbol a in AllSymbols)
        foreach (SlotSymbol b in AllSymbols)
        foreach (SlotSymbol c in AllSymbols)
            if (Evaluate(new[] { a, b, c }, 1).IsWin)
                total += SymbolProbability(a) * SymbolProbability(b) * SymbolProbability(c);
        return total;
    }

    static int Sum(IEnumerable<int> values) { int s = 0; foreach (int v in values) s += v; return s; }
}

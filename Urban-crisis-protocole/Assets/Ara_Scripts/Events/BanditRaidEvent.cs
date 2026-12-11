using System.Collections;
using UnityEngine;

public class BanditRaidEvent : MonoBehaviour
{
    [System.Serializable]
    public class MoneyBuilding
    {
        public Transform building;
        public Transform[] approachPoints;
        public Transform insidePoint;
        public Transform spawnPoint;
    }

    [SerializeField]
    private Bandit banditPrefab;

    [SerializeField]
    private Transform spawnPoint;

    [SerializeField]
    private MoneyBuilding[] moneyBuildings;

    [SerializeField]
    private int banditCount = 3;

    [SerializeField]
    private float spawnInterval = 1.5f;

    [SerializeField]
    private float moneyPerBandit = 100;

    [SerializeField]
    private bool startAutomatically = true;

    [SerializeField]
    private float startDelay = 2;

    private bool raidRunning;
    private int remainingBandits;
    private int spawnedBandits;
    private float spawnTimer;
    private float totalStolen;
    private string message = "Ready for a raid.";
    [SerializeField] private bool showStandalonePanel = true;
    public bool IsRunning => raidRunning;
    public int BanditCount => Mathf.Max(0, banditCount);
    public string Status => message;
    public MoneyBuilding[] Targets => moneyBuildings;
    public void Capture(CityRaidSave saved)
    {
        saved.active = raidRunning; saved.spawned = spawnedBandits; saved.remaining = remainingBandits; saved.banditCount = banditCount;
        saved.spawnTimer = spawnTimer; saved.totalStolen = totalStolen; saved.status = message;
        if (!raidRunning) return;
        foreach (var bandit in GetComponentsInChildren<Bandit>())
        {
            var state = bandit.Capture(); if (state != null) saved.bandits.Add(state);
        }
    }
    public void Restore(CityRaidSave saved, MoneyBuilding[] targets)
    {
        moneyBuildings = targets; raidRunning = saved.active; spawnedBandits = saved.spawned;
        remainingBandits = saved.remaining; spawnTimer = saved.spawnTimer; totalStolen = saved.totalStolen; message = saved.status ?? "";
        if (!raidRunning) return;
        foreach (var state in saved.bandits)
        {
            var bandit = Instantiate(banditPrefab, state.position, state.rotation, transform);
            bandit.Restore(this, moneyBuildings[state.targetIndex], state);
        }
        if (spawnedBandits < banditCount) StartCoroutine(SpawnBandits());
    }

    public void Configure(Bandit prefab, Transform entrance, MoneyBuilding[] targets)
    {
        banditPrefab = prefab;
        spawnPoint = entrance;
        moneyBuildings = targets;
        startAutomatically = false;
        showStandalonePanel = false;
    }

    public void SetTargets(MoneyBuilding[] targets)
    {
        if (!raidRunning) moneyBuildings = targets;
    }

    public void StopRaid()
    {
        StopAllCoroutines();
        foreach (Bandit bandit in GetComponentsInChildren<Bandit>()) Destroy(bandit.gameObject);
        raidRunning = false;
        remainingBandits = 0;
        message = "Security secured the area.";
    }

    private IEnumerator Start()
    {
        if (startAutomatically)
        {
            yield return new WaitForSeconds(startDelay);
            StartRaid();
        }
    }

    public void StartRaid()
    {
        if (raidRunning || banditPrefab == null || spawnPoint == null || moneyBuildings == null || moneyBuildings.Length == 0)
            return;

        raidRunning = true;
        remainingBandits = banditCount;
        spawnedBandits = 0; spawnTimer = 0f;
        totalStolen = 0;

        message = "Bandits are approaching!";

        StartCoroutine(SpawnBandits());
    }

    private IEnumerator SpawnBandits()
    {
        while (spawnedBandits < banditCount)
        {
            while (spawnTimer > 0f) { spawnTimer -= Time.deltaTime; yield return null; }
            // Répartit les bandits entre les bâtiments configurés.
            int targetIndex = spawnedBandits % moneyBuildings.Length;
            MoneyBuilding target = moneyBuildings[targetIndex];

            Vector3 entrance = target.spawnPoint != null ? target.spawnPoint.position : spawnPoint.position;
            Bandit bandit = Instantiate(
                banditPrefab,
                entrance,
                Quaternion.identity,
                transform
            );

            bandit.BeginRaid(this, target, entrance, targetIndex);
            spawnedBandits++; spawnTimer = spawnInterval;

            yield return null;
        }
    }

    public float StealMoney(MoneyBuilding target)
    {
        if (target == null || target.building == null) return 0f;
        CityStructure structure = target.building.GetComponent<CityStructure>();
        if (structure != null && structure.IsDestroyed) return 0f;
        float availableMoney = Mathf.Max(0, PlayerInfo.Instance.GetMoney);
        float stolenMoney = Mathf.Min(moneyPerBandit, availableMoney);

        PlayerInfo.Instance.AddMoney(-stolenMoney);
        CityEmergencyLog.Lost("raid", stolenMoney);
        totalStolen += stolenMoney;

        message = target.building.name + " : " + stolenMoney + " dollars stolen.";

        return stolenMoney;
    }

    public void BanditEscaped()
    {
        remainingBandits--;

        if (remainingBandits == 0)
        {
            raidRunning = false;
            message = "The raid is over.";
        }
    }

    private void OnGUI()
    {
        if (!showStandalonePanel) return;
        GUILayout.BeginArea(new Rect(15, 15, 330, 200), GUI.skin.box);

        GUILayout.Label("RAID DES BANDITS");
        GUILayout.Label("Argent : " + PlayerInfo.Instance.GetMoney + " $");
        GUILayout.Label("Money stolen: " + totalStolen + " $");
        GUILayout.Label("Bandits restants : " + remainingBandits);
        GUILayout.Label(message);

        if (!raidRunning && GUILayout.Button("Lancer le raid"))
        {
            StartRaid();
        }

        GUILayout.EndArea();
    }
}

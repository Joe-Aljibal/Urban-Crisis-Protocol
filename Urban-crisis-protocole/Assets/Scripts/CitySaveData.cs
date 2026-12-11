using System;
using System.Collections.Generic;
using UnityEngine;

// Data only: Unity object references never appear in the on-disk JSON.
[Serializable] public class CitySaveData
{
    public int version = 1;
    public CityEconomySave player = new CityEconomySave(), ai = new CityEconomySave();
    public List<CityBuildingSave> buildings = new List<CityBuildingSave>();
    public List<CityResourceSave> depleted = new List<CityResourceSave>();
    public List<CityDeliverySave> pendingDeliveries = new List<CityDeliverySave>();
    public CityScenarioSave scenario = new CityScenarioSave();
    public CityFireSave fire = new CityFireSave();
    public CityDisasterSave disaster = new CityDisasterSave();
    public CityOutageSave outage = new CityOutageSave();
    public CityRaidSave raid = new CityRaidSave();
    public CityBombSave bomb = new CityBombSave();
    public List<CityReportSave> activeReports = new List<CityReportSave>(), reports = new List<CityReportSave>();
    public int deliveredWood;
    public float medicalExpenses;
    public float hour;
}
[Serializable] public class CityEconomySave
{
    public float money, research, satisfaction, simulationRemainder;
    public int food;
    public int[] resources, exploited;
    public List<BuildingTypes> houses, businesses, electricity, water, military;
}
[Serializable] public class CityBuildingSave
{
    public string card, kind, owner;
    public Vector3 position, scale;
    public Quaternion rotation;
    public Vector3[] occupied;
    public float health, operationElapsed, operationDuration, repairRate, residents;
    public int level, operation;
    public bool destroyed;
}
[Serializable] public class CityResourceSave { public Vector3 position; public ResourceType type; }
[Serializable] public class CityDeliverySave { public string owner; public ResourceType type; public int amount; public bool rewardExtraction; }
[Serializable] public class CityScenarioSave
{
    public int step;
    public bool[] legacyMissions;
    public bool containedFire, challengeActive;
    public string challengeName, notice;
    public List<int> fireDamage = new List<int>();
}
[Serializable] public class CityFireSave
{
    public int stage, affected = -1;
    public float timer, damageTimer;
    public bool spread, hasResource;
    public bool responseEnRoute;
    public int responseStation = -1;
    public Vector3 responsePosition;
    public Vector3 location, resourcePosition;
    public ResourceType resourceType;
    public string message;
    public List<int> damaged = new List<int>();
}
[Serializable] public class CityDisasterSave
{
    public int phase, type, lightningCount;
    public float timer, damageTimer;
    public bool mitigated;
    public Vector3 location, direction, tornadoStart, tornadoEnd;
    public string status;
    public List<int> damaged = new List<int>();
}
[Serializable] public class CityOutageSave { public bool active; public float timer; }
[Serializable] public class CityRaidTargetSave { public int building = -1; public Vector3 position, entrance, spawn; }
[Serializable] public class CityBanditSave
{
    public int targetIndex, phase, waypoint;
    public float wait;
    public bool carrying;
    public Vector3 position, escape;
    public Quaternion rotation;
}
[Serializable] public class CityRaidSave
{
    public bool active;
    public int spawned, remaining, banditCount;
    public float spawnTimer, totalStolen;
    public string status;
    public List<CityRaidTargetSave> targets = new List<CityRaidTargetSave>();
    public List<CityBanditSave> bandits = new List<CityBanditSave>();
}
[Serializable] public class CityBombSave { public bool active; public Vector3 position, velocity; public Quaternion rotation; }
[Serializable] public class CityReportSave
{
    public string id, name;
    public int exposed, protectedResidents, maxInjured, group;
    public float responseCost, recoveryCost, losses, reward, duration;
    public bool prepared;
    public List<int> damaged = new List<int>();
    public List<int> destroyedBuildings = new List<int>();
}

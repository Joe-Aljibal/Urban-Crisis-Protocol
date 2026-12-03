using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Run in batch mode with -executeMethod CityEmergencyCheck.Run.
[InitializeOnLoad]
public static class CityEmergencyCheck
{
    private const string Running = "CityEmergencyCheck.Running";
    static CityEmergencyCheck() { EditorApplication.update += Update; }
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Running, true);
        EditorApplication.EnterPlaymode();
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static CityPreparednessFacility Facility(Vector3 position, bool shelter)
    {
        var obj = new GameObject(shelter ? "Test shelter" : "Test generator");
        obj.transform.position = position;
        var structure = obj.AddComponent<CityStructure>(); structure.Configure("Test", Color.white);
        var facility = obj.AddComponent<CityPreparednessFacility>(); facility.Configure(shelter); return facility;
    }
    private static House Home(CityData city, HousesSO data, Vector3 position)
    {
        var obj = new GameObject("Test home"); obj.transform.position = position;
        var house = obj.AddComponent<House>(); house.houseSO = data; house.SetCityData(city);
        var structure = obj.AddComponent<CityStructure>(); structure.Configure("Test", Color.white);
        city.RegisterBuilding(house); return house;
    }
    private static void Update()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying) return;
        try
        {
            var data = ScriptableObject.CreateInstance<HousesSO>();
            Set(data, "population", 5); Set(data, "electricityNeeded", 5);
            var city = new CityData();
            var generator = Facility(Vector3.zero, false);
            var near = Home(city, data, new Vector3(10, 0, 0));
            var far = Home(city, data, new Vector3(100, 0, 0));
            city.SetPowerOutage(true);
            Check(near.HasEnoughElectricity() && !far.HasEnoughElectricity(), "Backup power must apply only within coverage during an outage.");
            generator.GetComponent<CityStructure>().DestroyObject(); city.RecalculateBuildings();
            Check(!near.HasEnoughElectricity(), "A destroyed generator must not supply buildings.");
            generator.GetComponent<CityStructure>().Repair(); city.RecalculateBuildings();
            Check(near.HasEnoughElectricity(), "A repaired generator must restore its local supply.");
            var shelter = Facility(new Vector3(200, 0, 0), true);
            Check(CityPreparednessFacility.HasShelter(new Vector3(210, 0, 0)) && !CityPreparednessFacility.HasShelter(Vector3.zero), "Shelters must cover only nearby positions.");
            shelter.GetComponent<CityStructure>().DestroyObject();
            Check(!CityPreparednessFacility.HasShelter(new Vector3(210, 0, 0)), "Destroyed shelters must not protect residents.");
            var events = new GameObject("Concurrent test events");
            var fire = events.AddComponent<CityFireEvent>();
            var outage = events.AddComponent<CityPowerOutage>();
            fire.StartFireEvent(); outage.TriggerOutage();
            Check(fire.HasAlert && outage.IsActive, "Fire and blackout must be active independently.");
            Check(near.enabled && !far.enabled, "A blackout must interrupt only buildings without backup coverage.");
            Check(outage.DispatchRepair() && far.enabled && fire.HasAlert, "Repairing a blackout must restore unprotected buildings without clearing a concurrent fire.");
            int previousReports = CityEmergencyLog.History.Count;
            CityEmergencyLog.Begin("test", "Test incident", Vector3.zero, 20f);
            CityEmergencyLog.Spent("test", 100f);
            CityEmergencyLog.Damaged("test", near.GetComponent<CityStructure>());
            CityEmergencyLog.End("test", false);
            var report = CityEmergencyLog.History[0];
            Check(CityEmergencyLog.History.Count == previousReports + 1 && report.ResponseCost == 100f && report.DamagedBuildings.Count == 1, "The incident report must retain response costs and unique damaged buildings.");
            SessionState.SetBool(Running, false); Debug.Log("CITY_EMERGENCY_CHECK_PASSED"); EditorApplication.Exit(0);
        }
        catch (Exception error) { SessionState.SetBool(Running, false); Debug.LogException(error); EditorApplication.Exit(1); }
    }
}

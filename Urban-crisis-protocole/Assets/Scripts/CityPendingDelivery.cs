using System.Collections.Generic;
using UnityEngine;

// Restored cargo is credited on the next simulation second, exactly once.
public class CityPendingDelivery : MonoBehaviour
{
    private readonly List<CityDeliverySave> deliveries = new List<CityDeliverySave>();
    private float remaining = 1f;
    public void AddRange(IEnumerable<CityDeliverySave> items) { deliveries.AddRange(items); }
    public void Capture(List<CityDeliverySave> output) { output.AddRange(deliveries); }
    private void Update()
    {
        remaining -= Time.deltaTime;
        if (remaining > 0f) return;
        foreach (var item in deliveries)
        {
            if (!Cities.cities.TryGetValue(item.owner, out var city) || item.amount <= 0) continue;
            if (item.rewardExtraction) city.collectResource(item.type, item.amount); else city.AddResource(item.type, item.amount);
        }
        deliveries.Clear(); Destroy(gameObject);
    }
}

using System.Collections;
using UnityEngine;

public class Bandit : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 6;
    [SerializeField] private float timeInside = 2;
    [SerializeField] private GameObject model;
    [SerializeField] private GameObject moneyBag;
    [SerializeField] private Transform leftLeg;
    [SerializeField] private Transform rightLeg;
    private BanditRaidEvent raid;
    private BanditRaidEvent.MoneyBuilding target;
    private Vector3 escapePoint;
    private int targetIndex, phase, waypoint;
    private float wait;
    private bool carrying;

    public void BeginRaid(BanditRaidEvent owner, BanditRaidEvent.MoneyBuilding building, Vector3 escape, int index = 0)
    {
        raid = owner; target = building; escapePoint = escape; targetIndex = index;
        phase = waypoint = 0; wait = 0; carrying = false;
        if (moneyBag != null) moneyBag.SetActive(false);
        StartCoroutine(RobBuilding());
    }
    public CityBanditSave Capture()
    {
        return phase >= 5 ? null : new CityBanditSave { targetIndex = targetIndex, phase = phase, waypoint = waypoint, wait = wait,
            carrying = carrying, position = transform.position, rotation = transform.rotation, escape = escapePoint };
    }
    public void Restore(BanditRaidEvent owner, BanditRaidEvent.MoneyBuilding building, CityBanditSave saved)
    {
        raid = owner; target = building; targetIndex = saved.targetIndex; escapePoint = saved.escape;
        phase = saved.phase; waypoint = saved.waypoint; wait = saved.wait; carrying = saved.carrying;
        transform.SetPositionAndRotation(saved.position, saved.rotation);
        if (moneyBag != null) moneyBag.SetActive(carrying);
        if (model != null) model.SetActive(phase != 2);
        StartCoroutine(RobBuilding());
    }
    private IEnumerator RobBuilding()
    {
        while (phase < 5 && raid != null && target != null)
        {
            if (phase == 0)
            {
                while (waypoint < target.approachPoints.Length)
                { yield return WalkTo(target.approachPoints[waypoint].position); waypoint++; }
                phase = 1;
            }
            if (phase == 1)
            {
                yield return WalkTo(target.insidePoint.position);
                if (model != null) model.SetActive(false);
                wait = timeInside; phase = 2;
            }
            if (phase == 2)
            {
                while (wait > 0f) { wait -= Time.deltaTime; yield return null; }
                carrying = raid.StealMoney(target) > 0;
                if (moneyBag != null) moneyBag.SetActive(carrying);
                if (model != null) model.SetActive(true);
                waypoint = target.approachPoints.Length - 1; phase = 3;
            }
            if (phase == 3)
            {
                while (waypoint >= 0)
                { yield return WalkTo(target.approachPoints[waypoint].position); waypoint--; }
                phase = 4;
            }
            if (phase == 4)
            {
                yield return WalkTo(escapePoint); phase = 5;
                raid.BanditEscaped(); Destroy(gameObject);
            }
        }
    }
    private IEnumerator WalkTo(Vector3 destination)
    {
        while (Vector3.Distance(transform.position, destination) > 0.05f)
        {
            Vector3 direction = destination - transform.position;
            if (direction.sqrMagnitude > .0001f) transform.LookAt(destination);
            transform.position = Vector3.MoveTowards(transform.position, destination, moveSpeed * Time.deltaTime);
            float angle = Mathf.Sin(Time.time * 12) * 22;
            if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(angle, 0, 0);
            if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-angle, 0, 0);
            yield return null;
        }
        transform.position = destination;
        if (leftLeg != null) leftLeg.localRotation = Quaternion.identity;
        if (rightLeg != null) rightLeg.localRotation = Quaternion.identity;
    }
}

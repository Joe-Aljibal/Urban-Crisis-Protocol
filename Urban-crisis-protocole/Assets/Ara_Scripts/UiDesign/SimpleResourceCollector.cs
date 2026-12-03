using System.Collections.Generic;
using UnityEngine;

public class SimpleResourceCollector : MonoBehaviour
{
    private const float ResourceSearchDelay = 1f;
    private const float DelayAfterDelivery = 0.5f;
    private const float MinimumSquaredDirectionLength = 0.01f;

    [SerializeField] private float moveSpeed = 10f;
    [SerializeField] private float turnSpeed = 360f;
    [SerializeField] private float exploitationTime = 1.5f;
    [SerializeField] private float stoppingDistance = 2f;
    [SerializeField] private int resourceAmount = 1;
    [SerializeField] private TownType town;

    private Vector3 homePosition;
    private StaticResource targetResource;
    private ResourceType carriedResourceType;
    private ResourceType nextResourceType = ResourceType.Wood;
    private List<StaticResource> exploitedThisRound = new List<StaticResource>();
    private float exploitationTimer;
    private float searchTimer;
    private bool isExploiting;
    private bool isReturningHome;
    private GameObject carriedVisual;
    private bool demoSuppressed;

    public string CurrentAction { get; private set; } = "Searching for a resource";
    public int DeliveredResources { get; private set; }
    public CityDeliverySave PendingDelivery => isReturningHome ? new CityDeliverySave { owner = town == TownType.Human ? "PLAYER" : "AI", type = carriedResourceType, amount = resourceAmount, rewardExtraction = false } : null;

    private void Start()
    {
        homePosition = transform.position;
        carriedVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        carriedVisual.name = "Resource carried to depot";
        carriedVisual.transform.SetParent(transform, false);
        carriedVisual.transform.localPosition = new Vector3(0f, 1.1f, 0.55f);
        carriedVisual.transform.localScale = new Vector3(0.55f, 0.4f, 0.7f);
        Destroy(carriedVisual.GetComponent<Collider>());
        carriedVisual.SetActive(false);
    }

    private void Update()
    {
        bool suppress = town == TownType.Human && CityLifeDemo.Instance != null;
        if (demoSuppressed != suppress)
        {
            demoSuppressed = suppress;
            foreach (Renderer part in GetComponentsInChildren<Renderer>(true)) part.enabled = !suppress;
            foreach (Collider part in GetComponentsInChildren<Collider>(true)) part.enabled = !suppress;
            if (suppress && targetResource != null && targetResource.IsActiveResource) targetResource.IsAvailable = true;
            if (suppress) { targetResource = null; isExploiting = false; CurrentAction = "Build a station and house its workers."; }
        }
        if (suppress) return;
        bool unsafeArea = CityHazards.TryGetDanger(transform.position, out Vector3 dangerCenter);
        if (unsafeArea)
        {
            if (targetResource != null && targetResource.IsActiveResource)
                targetResource.IsAvailable = true;
            targetResource = null;
            isExploiting = false;
            Vector3 away = transform.position - dangerCenter;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            transform.position += away.normalized * moveSpeed * Time.deltaTime;
            CurrentAction = "Evacuating: fire";
            return;
        }

        if (isReturningHome)
        {
            ReturnHome();
            return;
        }

        if (targetResource != null && !targetResource.IsActiveResource)
        {
            targetResource = null;
            isExploiting = false;
        }
        if (targetResource == null)
        {
            isExploiting = false;
            SearchForResource();
            return;
        }

        if (isExploiting)
        {
            ExploitResource();
            return;
        }

        MoveToResource();
    }

    private void SearchForResource()
    {
        searchTimer -= Time.deltaTime;

        if (searchTimer > 0f)
            return;

        searchTimer = ResourceSearchDelay;
        targetResource = FindClosestResource();

        if (targetResource != null)
        {
            targetResource.IsAvailable = false;
            nextResourceType = GetOtherResourceType(targetResource.ResourceType);
            CurrentAction = "Going to " + GetResourceName(targetResource.ResourceType);
        }
        else
        {
            exploitedThisRound.Clear();
            CurrentAction = "Searching for a resource";
        }
    }

    private StaticResource FindClosestResource()
    {
        StaticResource resource = FindClosestResource(nextResourceType);

        if (resource == null)
        {
            resource = FindClosestResource(GetOtherResourceType(nextResourceType));
        }

        return resource;
    }

    private StaticResource FindClosestResource(ResourceType resourceType)
    {
        Transform[] resources = ResourceManager.GetResourceTransforms(resourceType);

        StaticResource closestResource = null;
        float closestDistance = float.MaxValue;

        foreach (Transform resourceTransform in resources)
        {
            if (resourceTransform == null || CityHazards.TryGetDanger(resourceTransform.position, out _)) continue;
            StaticResource resource = resourceTransform.GetComponent<StaticResource>();

            if (!resource.IsAvailable ||
                !resource.IsActiveResource ||
                exploitedThisRound.Contains(resource))
            {
                continue;
            }

            float distance = Vector3.Distance(transform.position, resourceTransform.position);

            if (distance < closestDistance)
            {
                closestResource = resource;
                closestDistance = distance;
            }
        }

        return closestResource;
    }

    private void MoveToResource()
    {
        if (MoveTo(targetResource.transform.position))
        {
            isExploiting = true;
            exploitationTimer = exploitationTime;
            CurrentAction = "Harvesting " + GetResourceName(targetResource.ResourceType);
        }
    }

    private void ExploitResource()
    {
        if (targetResource == null || !targetResource.IsActiveResource)
        {
            targetResource = null;
            isExploiting = false;
            return;
        }
        exploitationTimer -= Time.deltaTime;

        if (exploitationTimer > 0f)
            return;

        carriedResourceType = targetResource.ResourceType;
        if (carriedVisual != null)
        {
            carriedVisual.GetComponent<Renderer>().material.color = carriedResourceType == ResourceType.Wood ? new Color(.5f, .27f, .1f) : Color.gray;
            carriedVisual.SetActive(true);
        }
        exploitedThisRound.Add(targetResource);
        targetResource.Disable();
        if (town == TownType.Human) PlayerInfo.Instance.rewardExtraction(resourceAmount);
        targetResource = null;
        isExploiting = false;
        isReturningHome = true;
        CurrentAction = "Returning with " + GetResourceName(carriedResourceType);
    }

    private void ReturnHome()
    {
        if (!MoveTo(homePosition))
            return;

        TownResourceStatistics.AddResource(town, carriedResourceType, resourceAmount);
        if (carriedVisual != null) carriedVisual.SetActive(false);

        DeliveredResources += resourceAmount;
        isReturningHome = false;
        searchTimer = DelayAfterDelivery;
        CurrentAction = "Resource delivered";
    }

    private ResourceType GetOtherResourceType(ResourceType resourceType)
    {
        if (resourceType == ResourceType.Wood)
            return ResourceType.Stone;

        return ResourceType.Wood;
    }

    private string GetResourceName(ResourceType resourceType)
    {
        if (resourceType == ResourceType.Wood)
            return "wood";

        return "stone";
    }

    private bool MoveTo(Vector3 destination)
    {
        destination.y = transform.position.y;

        Vector3 direction = destination - transform.position;

        if (direction.sqrMagnitude > MinimumSquaredDirectionLength)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRotation,
                turnSpeed * Time.deltaTime
            );
        }

        transform.position = Vector3.MoveTowards(
            transform.position,
            destination,
            moveSpeed * Time.deltaTime
        );

        return Vector3.Distance(transform.position, destination) <= stoppingDistance;
    }

    private void OnDisable()
    {
        if (targetResource != null && targetResource.IsActiveResource)
        {
            targetResource.IsAvailable = true;
        }
    }
}

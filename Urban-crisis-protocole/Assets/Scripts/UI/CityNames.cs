using System.Collections.Generic;

// French player-facing names for the building data assets (which use English names).
public static class CityNames
{
    private static readonly Dictionary<string, string> names = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
    {
        { "Small House", "Petite maison" }, { "Medium House", "Maison moyenne" }, { "Large House", "Grande maison" },
        { "Small Apartment", "Petit immeuble" }, { "Medium Apartment", "Immeuble moyen" }, { "Large Apartment", "Grand immeuble" },
        { "Gas Station", "Station-service" }, { "Diner", "Restaurant" }, { "Fast Food", "Restauration rapide" },
        { "Office Building", "Immeuble de bureaux" }, { "Office", "Bureaux" }, { "Super Market", "Supermarché" },
        { "Solar Panel", "Panneaux solaires" }, { "Solar Panels", "Panneaux solaires" }, { "Wind Turbines", "Éoliennes" },
        { "Wind Turbine", "Éolienne" }, { "Coal Power Station", "Centrale à charbon" }, { "Coal Power Plant", "Centrale à charbon" },
        { "Solar Plant", "Centrale solaire" }, { "Nuclear Plant", "Centrale nucléaire" }, { "Water Silo", "Château d’eau" },
        { "Water Reservoir", "Réservoir d’eau" }, { "Water Plant", "Station de traitement d’eau" },
        { "Water Treatment Plant", "Station de traitement d’eau" }, { "Military Base", "Base militaire" },
        { "Wood Hut Station", "Scierie" }, { "Stone Hut Station", "Carrière" }, { "Research Facility", "Centre de recherche" },
    };

    // Strips a leading emoji/symbol and translates known names; unknown names are returned cleaned.
    public static string Fr(string name)
    {
        if (string.IsNullOrEmpty(name)) return name;
        int start = 0;
        while (start < name.Length && !char.IsLetterOrDigit(name[start])) start++;
        string clean = name.Substring(start).Trim();
        return names.TryGetValue(clean, out var fr) ? fr : clean;
    }

    public static string FrenchName(this IBuildingSO so) => so == null ? null : Fr(so.GetBuildingName());

    public static string ResidentText(string value) => value switch
    {
        "Collector" => "Récolteur", "Shop worker" => "Employé de commerce", "Resident" => "Habitant",
        "At home" => "À la maison", "Going home" => "Rentre à la maison", "Going to the station" => "Vers la station",
        "Going to work" => "Vers le travail", "Working at a shop" => "Travaille dans un commerce", "At work" => "Au travail",
        "Going to a resource" => "Vers la ressource", "Looking for resources" => "Recherche de ressources",
        "Harvesting" => "Récolte", "Taking cargo to a depot" => "Transport vers un dépôt",
        "Taking cargo to the depot" => "Transport vers le dépôt", "Resource delivered" => "Ressource livrée",
        "Visiting a shop" => "Visite un commerce", "Inside a shop" => "Dans un commerce", "Walking" => "Se promène",
        "Evacuating" => "Évacuation", "Going to shelter" => "Vers un abri", "Sheltering" => "À l’abri",
        "Depot unavailable: sheltering" => "Dépôt indisponible : à l’abri", _ => value
    };
}

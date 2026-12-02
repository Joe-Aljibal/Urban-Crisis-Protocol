> Rapport initial : les validations et les limites indiquées ici correspondent à la première intervention. Voir `RAPPORT_INTERFACE_EFFETS.md` pour les tests Unity et les modifications ultérieurs.

# Rapport de travail — Urban Crisis Protocol

## Périmètre et limites

Travail effectué directement dans le projet Unity ouvert, notamment sur la scène `Assets/Scenes/IntegratedCity.unity`. L’examen a porté sur la scène intégrée, les scripts de simulation, de bâtiments, d’interface, d’événements, de caméra et les contrôles d’intégration existants ; il ne constitue pas un audit exhaustif de tous les modèles, assets et scènes. Le jeu n’est pas prêt à être déclaré publiable sans les validations ci-dessous.

## Problèmes identifiés et corrections

- **Jour/nuit** : les 12 heures diurnes et nocturnes avaient chacune la même durée réelle. Le temps de cycle est maintenant réparti par défaut à 75 % entre 06 h et 18 h, et 25 % entre 18 h et 06 h ; la proportion est réglable dans l’inspecteur. La scène utilise un cycle de 120 secondes simulées et une lumière ambiante nocturne de 0,3. La transition lumineuse est lissée. Le temps accéléré et la pause restent commandés par `Time.timeScale`.
- **Logement et emplois** : une maison alimentée ajoutait immédiatement toute sa capacité à la population ; elle possède maintenant une capacité et une occupation distinctes. Les résidents arrivent ou partent progressivement à chaque seconde simulée. La cible dépend des logements intacts, des emplois, de l’état du bâtiment et de son alimentation électrique et en eau. Une demande minimale évite le blocage initial entre logements et emplois. Les résidents privés de services ne sont pas comptés comme travailleurs disponibles. Cette règle est un modèle de départ à équilibrer, pas une simulation complète de satisfaction ou de sécurité.
- **Économie** : les commerces et casinos créditaient individuellement le trésor chaque seconde ; la base militaire débitait séparément sa solde. Ces flux sont regroupés dans `CityData` : revenus, dépenses et solde sont recalculés à partir des bâtiments enregistrés. Les recettes varient selon l’électricité, les travailleurs affectés et l’état du bâtiment ; l’entretien générique vaut actuellement 0,05 % du prix par seconde simulée. La solde militaire utilise la valeur de son asset lorsqu’elle est active. Ces paramètres nécessitent un équilibrage en partie réelle. L’interface affiche les trois flux et le revenu effectif du bâtiment sélectionné.
- **Catastrophes et services** : les dommages et les coupures réduisent ou interrompent les recettes et l’emploi ; les bâtiments de production et de services ont des frais d’entretien. Les alertes d’incendie et de coupure apparaissent au tableau de bord. Les effets d’incendie montent en intensité, comprennent de la fumée, une lumière et une extinction progressive ; un clip audio facultatif peut être affecté dans l’inspecteur. Les limites de particules restent explicites. Le clip n’a pas été créé ni affecté.
- **Bombe et caméra** : la vitesse de chute est plafonnée à 15 unités par seconde, réglable dans l’inspecteur. L’onde visuelle se résorbe progressivement, un tremblement amorti de la caméra est déclenché et une référence d’effet manquante ne provoque plus d’exception à la détonation. Les sons existants restent utilisés lorsqu’ils sont renseignés. La caméra accepte ZQSD/WASD selon les touches physiques A/W/S/D, avec déplacement relatif à l’orientation et lissage indépendant de la vitesse du jeu.
- **Interface et robustesse** : les deux scripts d’interface utilisent le même nombre de travailleurs disponibles ; la fiche d’un logement indique occupation, capacité et état. Des infobulles ont été ajoutées aux catégories principales. Le menu d’accueil ne déréférence plus un clavier absent. Le besoin électrique affiché d’une base militaire tient compte de l’alimentation reçue.

## Fichiers modifiés

- `Assets/Scenes/IntegratedCity.unity`
- `Assets/Ara_Scripts/UiDesign/DayNightCycle.cs`
- `Assets/Scripts/CityData.cs` et `Assets/Scripts/CityBuildingSimulation.cs`
- `Assets/Scripts/Buildings/Houses/House.cs`
- `Assets/Scripts/Buildings/Business/Business.cs` et `GambleBuilding.cs`
- `Assets/Scripts/Buildings/Military/MilitaryBase.cs`
- `Assets/Scripts/UI/JackCityUI.cs` et `Assets/UI Toolkit/Scripts/Stats/StatsUI.cs`
- `Assets/Ara_Scripts/Events/CityFireEvent.cs`
- `Assets/Ara_Scripts/BombeAtomique- Ara/Scripts/BombFallController.cs`, `BombDetonationController.cs` et `ExplosionAreaController.cs`
- `Assets/Ara_Scripts/Camera/TownCameraController.cs` et `Assets/Scripts/GameManager.cs`
- `Assets/Editor/CityEconomyCheck.cs` et `Assets/Editor/CityIncomeSpeedCheck.cs`

## Vérifications réalisées

- Compilation C# des sources listées dans `Assembly-CSharp.csproj` avec Roslyn et les références Unity locales : réussie après les modifications. Une première compilation sans la référence locale LLMUnity a échoué ; la compilation finale l’inclut.
- Compilation C# des scripts d’éditeur listés dans `Assembly-CSharp-Editor.csproj` contre les sources compilées : réussie. Ces compilations indépendantes ne remplacent pas l’import, les générateurs ni la compilation dans Unity.
- Contrôle statique de la scène : référence GUID de l’horloge et valeurs 120 secondes, 75 % et lumière nocturne vérifiées dans le fichier de scène.
- Les contrôles existants de l’économie et de la vitesse ont été adaptés à l’arrivée progressive des habitants et au bilan net. Le contrôle économique vérifie aussi les fractions de seconde, les recettes partielles et l’effet d’une coupure. **Ces contrôles n’ont pas pu être exécutés.**
- Une tentative d’ouverture du projet en Unity 6000.5.0f1 en mode batch a échoué pendant l’initialisation du client de licence, avant l’import et les tests. Aucun résultat Play Mode, visuel, sonore, FPS ou build ne peut donc être revendiqué. La compilation dotnet classique n’a pas pu être utilisée faute de restauration des dépendances ; la compilation Roslyn ci-dessus a servi de contrôle statique.
- Aucune mesure sur plusieurs machines ou sur toute la carte n’a été réalisée. Le dépôt Git n’était pas accessible depuis cet environnement ; aucun état initial des modifications utilisateur n’a pu être comparé.

## Améliorations restantes, par priorité

### Critique

- Ouvrir le vrai projet avec une licence Unity fonctionnelle, laisser l’import se terminer, exécuter les contrôles `CityEconomyCheck.Run` et `CityIncomeSpeedCheck.Run`, puis corriger toute régression en Play Mode. Tester pause, 1× et 2×, placement, vente, destruction, réparation, coupure et nouvelle partie.
- Tester la scène et la carte entière, les références des scènes/prefabs, les sauvegardes et chargements, les transitions, les builds et les journaux ; effectuer un profilage CPU/GPU/mémoire sur les configurations cibles. Aucun niveau de performance ou de stabilité commercial n’est garanti ici.
- Découpler l’avancement de la simulation de `DayNightCycle` : actuellement la scène intégrée doit comporter exactement une horloge active. Ajouter des tests de changement de scène, sauvegarde et reprise. Vérifier aussi les autres scènes et leurs cycles éventuels.

### Élevée

- Équilibrer les prix, les flux et la croissance avec des parties représentatives ; rendre les coûts d’entretien et les paramètres de croissance configurables par type de bâtiment. Définir clairement le traitement des dettes et des recettes d’extraction, qui restent des transactions ponctuelles existantes.
- Compléter l’écosystème : eau et ressources industrielles pour les entreprises, satisfaction, sécurité, couverture des services, déplacement et récupération des habitants après catastrophe. Le modèle actuel n’implémente pas ces mécanismes complets et ne représente pas les chaînes industrielles.
- Revoir la répartition des travailleurs et de l’électricité, actuellement priorisée par ordre d’enregistrement, et la persistance des habitants. Éviter des calculs et allocations répétés lorsque la ville grandit.
- Valider en jeu la visibilité nocturne, les matériaux de particules sous URP, l’équilibre des sons, l’onde de choc et l’ergonomie du tableau de bord à plusieurs résolutions. Affecter des sons sous licence appropriée.

### Moyenne

- Ajouter des temps et des barres de progression pour construction et réparation, des infobulles complètes au survol des bâtiments, un historique des alertes, et des transitions de menu cohérentes.
- Ajouter des objectifs, paliers de progression, scénarios, niveaux de difficulté et événements variés ; tester la jouabilité et l’équilibre sur des parties longues.
- Vérifier les collisions de l’interface et de la caméra, l’accessibilité, la navigation clavier/manette, les traductions et l’adaptation des commandes aux dispositions de clavier.

### Faible

- Harmoniser les icônes, la typographie, les matériaux et le mixage ; remplacer les effets procéduraux de prototype par des assets optimisés et validés artistiquement.
- Préparer configuration graphique, crédits, licences des assets, paramètres de confidentialité, documentation et contrôles de distribution commerciale après validation du jeu.

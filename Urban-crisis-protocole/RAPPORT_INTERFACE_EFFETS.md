# Interface, effets et performances — complément du 1 décembre 2026

## Modifications

- Les bâtiments placés passent par une construction de cinq secondes de jeu. Ils restent indisponibles pendant l’opération, puis leur production et leur éventuelle récompense de recherche sont activées. La pause et la vitesse de simulation s’appliquent à cette durée.
- La fiche du bâtiment montre le pourcentage et une barre pendant la construction ou la réparation. Un bouton lance une réparation payante de six secondes ; les dommages subis pendant la réparation restent pris en compte. L’infobulle au survol indique le nom, l’état, la condition, les besoins manquants et la progression éventuelle. Des infobulles supplémentaires décrivent les boutons.
- Les actions de restauration globale des anciens panneaux d’urgence restent instantanées : seule la réparation lancée depuis la fiche d’un bâtiment dispose de la nouvelle progression.
- L’incendie comporte de la fumée, des braises, une lumière et un son synthétique original. Le matériau et le masque de particule utilisent le pipeline URP du projet ; le point d’émission a été relevé sur le bâtiment. La capture de contrôle a permis de trouver puis de corriger des particules roses. Les trois références au matériau manquant du prefab d’explosion ont été remplacées par ce matériau compatible ; le volume de la détonation a été ramené à 0,9.
- Les images de contrôle sont disponibles dans `.utmp/fire-validation.png` et `.utmp/explosion-validation.png`. La seconde capture porte sur les particules du prefab, pas sur l’intégralité de la séquence de bombe et de l’onde de choc.

## Vérifications

- Import et compilation par Unity 6000.5.0f1 : réussis.
- `CityEconomyCheck` : vérifie notamment suspension pendant la construction, progression et pause, réparation progressive, dommages pendant réparation et reconstruction.
- `CityPlacementCheck` : vérifie notamment la barre de construction, le bouton de réparation, son coût et sa progression dans la fiche.
- `CityIncomeSpeedCheck`, `CityMapRegressionCheck` et `CityWideEventsCheck` : exécutés avec succès au cours de cette intervention. `CityEconomyCheck` et `CityPlacementCheck` ont été relancés avec succès après l’ajustement final de la récompense de recherche.
- Analyse numérique du fichier sonore : mono, 22 050 Hz, six secondes, crête à environ 47 % de l’échelle et raccord de boucle à zéro. Une écoute et un réglage de mixage en jeu restent nécessaires.
- Unity a émis au démarrage une `ArgumentOutOfRangeException` dans `UnityEditor.Search.SearchDatabase.GetDefaultSearchDatabase`, en dehors des scripts du jeu. Les contrôles cités sont néanmoins allés jusqu’à leur marqueur de succès. Cette exception de l’éditeur reste à investiguer.

## Mesures de rendu

Machine disponible : Intel Core 5 210H, NVIDIA GeForce RTX 4050 Laptop GPU, Direct3D 12, profil PC. Le banc d’essai rend explicitement la caméra hors écran, avec trois secondes d’échauffement et six secondes de mesure par cas. Le scénario d’explosion utilise le prefab isolé et ne représente pas une explosion complète soutenue. Il s’agit de résultats de l’éditeur sur une petite scène, sans l’interface complète ni la charge d’une grande ville ; ils ne certifient ni le GPU ni les performances d’un build commercial.

| Résolution | Scénario | Images/s moyennes | 95e percentile du temps d’image |
|---|---|---:|---:|
| 640 × 360 | Repos | 341,41 | 3,75 ms |
| 640 × 360 | Incendie | 378,80 | 3,17 ms |
| 640 × 360 | Prefab d’explosion | 396,07 | 3,02 ms |
| 1 280 × 720 | Repos | 337,57 | 4,25 ms |
| 1 280 × 720 | Incendie | 289,03 | 5,08 ms |
| 1 280 × 720 | Prefab d’explosion | 373,72 | 3,34 ms |

Ces courts échantillons présentent une variabilité importante : ils ne permettent pas d’attribuer précisément un coût aux effets. Le profil Mobile est exclu de la cible Standalone par les paramètres du projet, donc il n’a pas été mesuré ici. Le CSV brut est `.utmp/performance-render.csv`. Le contrôle peut être relancé sur une autre machine avec Unity et `-executeMethod CityPerformanceCheck.Run`, sans l’option `-nographics`.

## À poursuivre

- Tester le rendu et le son dans une partie jouée, notamment tout le cycle d’une bombe, avec différentes distances de caméra, pendant la pause et en vitesse accélérée.
- Profiler un build sur les machines minimales et recommandées, plusieurs résolutions, une ville dense et des catastrophes simultanées, avec relevés CPU, GPU, mémoire et temps d’image.
- Ajouter une progression aux restaurations globales des panneaux d’urgence si elles doivent elles aussi prendre du temps ; harmoniser leurs coûts et leur interaction avec les réparations individuelles.

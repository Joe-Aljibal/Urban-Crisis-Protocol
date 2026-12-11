# Guide de test des fonctionnalités ajoutées

## Démarrer

1. Ouvrir le projet avec Unity 6000.5.0f1 et ouvrir `Assets/Scenes/HomeScreen.unity`.
2. Lancer le mode Play, donner le focus à la fenêtre Game et appuyer sur Entrée. La scène `IntegratedCity` se charge.
3. Pour les tests d'urgences, construire d'abord une maison et attendre la fin du chantier et l'arrivée d'habitants. La plupart des actions exigent aussi suffisamment d'argent ou de bois.

## Interface et informations

- **Barre de ressources** : vérifier en haut l'argent, la population, l'électricité et l'eau. Placer des bâtiments et observer la mise à jour des valeurs. Les icônes et les compteurs doivent rester espacés.
- **Navigation et panneaux** : consulter l'objectif à gauche, les catégories de construction en bas et cliquer sur un bâtiment pour afficher ses informations à droite. Survoler les cartes et sélectionner un bâtiment pour voir les indications et les contours.
- **Habitants et guide** : ouvrir le bouton des travailleurs en bas et vérifier les effectifs et les activités visibles. Ouvrir le guide avec le bouton `?` ou H, puis vérifier les raccourcis et explications. Après une crise, consulter `Bilan des crises` ; les coûts d'intervention, de réparation globale et les pertes suivies sont distincts.
- **Boutons indisponibles** : déclencher un feu sans caserne terminée, ouvrir le centre d'urgence avec F et chercher la raison affichée sous le bouton d'envoi. Les coûts et les ressources manquantes apparaissent aussi près d'autres actions.
- **Raccourcis** : essayer E pour la construction, R pour tourner un bâtiment en placement, F pour les urgences, O pour changer de vue de carte et V pour changer de ville. Maintenir Espace pour accélérer la simulation ; le bouton de vitesse permet également de choisir 1x ou 2x. Échap ouvre le menu pause.

## Sauvegarde et chargement

1. Construire une maison, puis appuyer sur **Ctrl+S** ou cliquer sur **Save (Ctrl+S)**. Vérifier le message `Game saved.` à gauche. La sauvegarde manuelle remplace le précédent emplacement manuel.
2. Faire une modification visible, par exemple placer un deuxième bâtiment, puis appuyer sur **F9** ou cliquer sur **Load (F9)**. Vérifier que la ville revient à son état enregistré. Le chargement remplace l'état courant.
3. Laisser le jeu tourner deux minutes sans pause. Cliquer sur **Autosave** pour charger l'emplacement automatique séparé. Une sauvegarde manuelle n'écrase pas l'autosauvegarde.
4. On peut aussi enregistrer une ville avec recherche, objectifs ou urgences en cours, puis la recharger et vérifier leur état. Certaines courtes phases de transition d'urgence demandent d'attendre avant de sauvegarder ; le message du jeu l'indique.

Dans l'éditeur Unity, cliquer dans Game avant d'utiliser le raccourci. Si Unity intercepte Ctrl+S pour la scène, utiliser **F5** ou le bouton du jeu. **F9** charge la sauvegarde manuelle et **Maj+F9** l'autosauvegarde.

Pour essayer une sauvegarde de l'ancienne version CEGEP, placer `urban_crisis_manual.json` ou `urban_crisis_autosave.json` dans le dossier de sauvegarde du jeu, puis ouvrir le guide avec **H** et choisir le bouton de chargement de l'ancienne sauvegarde. L'import remplace la ville humaine et conserve la ville IA actuelle ; il est refusé pendant une crise et si des bâtiments se chevaucheraient. Le fichier d'origine reste intact. Les anciennes sauvegardes ne contiennent pas l'état des crises ; celui-ci repart donc à zéro. Après l'import, enregistrer dans le format actuel pour conserver la partie complète.

## Préparation et urgences

- **Prévisualisation de caserne** : ouvrir Events, choisir **Fire station**, puis observer le coût, le rayon et le nombre de maisons couvertes. **Cancel preview** annule sans frais ; **Build fire station** confirme. La caserne coûte 150 $ et 5 bois.
- **Couverture incendie** : après la construction, activer **Fire** dans les vues de carte et observer les maisons couvertes. La caserne opérationnelle réduit de moitié les dégâts du feu dans son rayon.
- **Incendie et pompiers** : choisir Events → **Fire**, puis F. Sur la fiche FIRE, utiliser **Focus on fire**, puis **Dispatch firefighters** quand la caserne est prête et que 100 $ sont disponibles. Observer le véhicule ; après extinction, choisir **Restore area** si des réparations sont nécessaires.
- **Panne et générateur** : construire Events → **Backup power** pour 200 $ et 5 bois, puis attendre sa construction. Déclencher Events → **Blackout**. Dans le centre d'urgence, consulter la fiche BLACKOUT et **Dispatch repair**. Les bâtiments proches d'un générateur opérationnel restent alimentés pendant la panne.
- **Tempête et abri** : construire Events → **Shelter** pour 200 $ et 5 bois, attendre sa construction, puis déclencher Events → **Storm**. Ouvrir la fiche correspondante avec F et essayer **Prepare response**. L'abri réduit l'exposition des piétons proches ; les habitants visibles essaient de s'y rendre.
- **Autres crises et interventions** : déclencher séparément **Raid**, **Tornado** ou **Earthquake** depuis Events. Examiner leur fiche, la localisation et les actions disponibles. Un raid peut recevoir **Dispatch security** ; l'aide médicale apparaît si des piétons sont blessés et que les conditions sont réunies. Seuls les pompiers disposent d'un véhicule mobile simulé.
- **Crises simultanées et historique** : déclencher par exemple un feu et une panne, puis ouvrir F pour voir leurs fiches séparées. Terminer les interventions et faire défiler le centre vers `INCIDENT HISTORY` pour voir les bilans de la session, dont habitants exposés, bâtiments endommagés, frais et éventuelle récompense.

## Carte, objectifs et vie de la ville

- **Vues de carte** : cliquer sur **Fire**, **Power**, **Water**, **Condition** et **Risk** à gauche, puis sur **Off**. Les contours et la légende changent selon la vue. La vue Risk montre les dangers actifs et l'absence de couverture incendie, pas une prédiction.
- **Scénario guidé** : suivre les cinq objectifs à gauche : terminer une maison, la fournir en eau et électricité, terminer une caserne, maîtriser un incendie et réparer les dommages. Observer la progression et la récompense après chaque étape.
- **Défis et partie libre** : après les cinq étapes, continuer à construire librement ou utiliser **Storm challenge** et **Quake challenge**. Un défi demande un bâtiment intact et aucune catastrophe déjà active ; le terminer et réparer les dommages donne 200 $.
- **Habitants et besoins** : sélectionner un habitant pour voir son activité, puis une maison pour consulter ses services et les besoins voisins. Après avoir ajouté de l'eau et de l'électricité, observer l'évolution de la satisfaction et de la population.
- **Travail, collecte et économie** : construire une `WoodHut` près d'arbres et attendre qu'un habitant disponible parte récolter et revienne livrer le bois. Construire un commerce et observer ses revenus, l'entretien et le bilan dans le tableau de bord.
- **Réparation, amélioration et recherche** : sélectionner un bâtiment endommagé et utiliser **Repair** si les fonds suffisent. Sur un bâtiment approprié en bon état, examiner le coût et les conditions d'**Upgrade**. Ouvrir l'arbre de recherche et vérifier les points et la population demandés pour les déblocages.

Le guide technique détaillé se trouve dans `DEMO_GESTION_CRISES.md`.

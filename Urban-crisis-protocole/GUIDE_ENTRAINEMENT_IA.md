# Ville IA et entraînement ML-Agents

Dans `Assets/Scenes/IntegratedCity.unity`, la ville IA construit automatiquement autour de son centre. Sans modèle entraîné ni entraîneur connecté, elle utilise une stratégie simple : production d'électricité et d'eau, logement, puis commerce. Elle paie ses constructions avec son propre budget. La touche **V** permet de voir sa ville.

L'agent choisit entre attendre et construire une petite maison, une station-service, un panneau solaire ou un silo d'eau. Il observe uniquement les ressources, les bâtiments et l'économie de la ville IA. Cette première version ne gère pas les crises et ne constitue pas une comparaison équilibrée entre les deux villes : certains mécanismes de la démonstration sont spécifiques au joueur.

## Préparer l'environnement

Le projet utilise Unity ML-Agents 4.0.3. Sur cette machine, l'environnement `.venv-mlagents` est déjà préparé avec Python 3.10.12 et les dépendances nécessaires. Pour le recréer sur une autre machine, installez Python 3.10.12, puis lancez dans PowerShell à la racine du projet :

```powershell
py -3.10 -m venv .venv-mlagents
.\.venv-mlagents\Scripts\python.exe -m pip install -r requirements-mlagents.txt
.\.venv-mlagents\Scripts\mlagents-learn.exe --help
```

## Entraîner

Ouvrez `Assets/Scenes/IntegratedCity.unity` dans Unity, sans lancer Play. Dans un terminal, exécutez :

```powershell
.\.venv-mlagents\Scripts\mlagents-learn.exe Config\cityBuilder.yaml --run-id=city-ai-01
```

Lorsque le terminal le demande, démarrez Play dans Unity. Le comportement s'appelle `CityAI`. L'entraînement remet les bâtiments et l'économie de la ville IA à zéro au début de chaque épisode ; utilisez une session de test, pas une partie à conserver. La ville du joueur n'est pas réinitialisée par l'agent. Les résultats sont écrits sous `results/`.

Pour utiliser un modèle obtenu, importez le fichier `.onnx` dans `Assets`, puis assignez-le au champ **Ai Model** du composant `CityConstruction` de la scène intégrée. Sans modèle assigné, la stratégie simple reste active. Aucun modèle entraîné n'est fourni par défaut.

# Description et chargement des modules

Un module ajoute des fonctionnalités à l’application sans modifier son code. Il regroupe une ou plusieurs **contributions**, de même type ou de types différents. Le module lui-même n’a pas de type : seules ses contributions comptent.

## Types de contributions

L’énumération `ContributionTypeEnum` définit les types reconnus. Chaque type correspond à un contrat du projet `DezignBaillies.Contracts`.

| Type | Contrat | Rôle | Exemples |
|---|---|---|---|
| `DatabaseAnalysis` | `IDatabaseAnalysis` | Se connecter à une base et la transformer en modèle du domaine. La page et le test de connexion en font partie. | SQLite, SQL Server, Oracle |
| `DiagramGeneration` | `IDiagramGeneration` | Transformer le modèle du domaine en diagramme, sous forme de texte. | Draw.io, Mermaid |
| `DiagramVisualization` | `IDiagramVisualization` | Afficher un diagramme déjà généré. | Draw.io, Mermaid |

Le modèle du domaine est le pivot : l’analyse le produit et la génération le lit. Chaque contribution peut donc être remplacée sans toucher aux autres.

## Déclaration dans `module.json`

Le fichier `module.json` décrit le module et ses contributions. Il se trouve dans le même dossier que les DLL du module.

```json
{
  "name": "SQLite 3.x",
  "version": "1.0.0",
  "author": "Alamasonthe",
  "description": "Extracts database schemas from SQLite.",
  "contributions": [
    {
      "id": "sqlite.database-analysis",
      "type": "DatabaseAnalysis",
      "label": "SQLite",
      "description": "Reads tables, columns, primary keys and foreign keys.",
      "supportedInterfaceTypes": [ "Wpf" ],
      "assembly": "SQLite.dll",
      "className": "SQLite.DatabaseAnalysis",
      "active": true
    }
  ]
}
```

| Champ d’une contribution | Obligatoire | Règle |
|---|---|---|
| `id` | Oui | Unique dans toute l’application. Il sert de clé dans le catalogue. |
| `type` | Oui | Nom exact d’une valeur de `ContributionTypeEnum`. |
| `label`, `description` | Oui | Textes en anglais, affichés dans l’application. |
| `supportedInterfaceTypes` | Non | Noms exacts de valeurs de `InterfaceTypeEnum`. |
| `assembly` | Oui | Nom de la DLL, sans chemin. |
| `className` | Oui | Nom complet de la classe, qui implémente le contrat du type déclaré. |
| `active` | Non | Seules les contributions dont la valeur est `true` sont chargées. |

Le module doit indiquer `name`, `version` et `contributions`. Les champs `author` et `description` sont facultatifs.

## Chargement au démarrage

Le chargement est identique pour les trois types de contributions.

```mermaid
flowchart TB
    A["FileModuleProvider lit les fichiers module.json"] --> B["Il charge les DLL et crée les contributions actives"]
    B --> C["CatalogService vérifie chaque contribution"]
    C -->|Fonctionnelle| D["IFeatureCatalog"]
    C -->|En erreur| E["Contribution écartée avec sa raison"]
    D --> F["IModuleLoadReport"]
    E --> F
    F --> G["Page Modules"]
```

- Les fichiers `module.json` sont cherchés dans le dossier `Modules` de l’application et dans ses sous-dossiers, puis lus par ordre de chemin.
- Chaque module possède son propre contexte de chargement. Seul `DezignBaillies.Contracts` est partagé avec l’application. Les modules restent chargés jusqu’à la fermeture de l’application.
- Chaque contribution est créée une fois au démarrage, puis partagée. Son constructeur peut demander les services enregistrés par Bootstrap, par exemple `IEntityFactory`.

## Règles de rejet

Une contribution en erreur est écartée seule. Les autres contributions du module restent disponibles. Elle est écartée dans les cas suivants :

- Son type ou un type d’interface est inconnu.
- Son identifiant, son libellé ou sa description manque.
- Sa DLL ou sa classe est introuvable, ou sa création échoue.
- Sa classe n’implémente pas le contrat de son type.
- Son identifiant est déjà utilisé. La première contribution chargée est gardée.

Le module entier est écarté dans les cas suivants :

- Son fichier `module.json` est illisible, ou la liste `contributions` est absente.
- Son nom ou sa version manque.
- Aucune de ses contributions n’est fonctionnelle.

Les autres modules continuent de se charger. Chaque rejet est écrit dans le journal et affiché dans la page **Modules**.

## Utilisation du catalogue

`IFeatureCatalog` contient uniquement des contributions fonctionnelles, rangées par type dans `DatabaseAnalyses`, `DiagramGenerators` et `DiagramViewers`. La clé est toujours l’identifiant de la contribution.

L’application choisit ensuite le type dont elle a besoin. Elle passe par `IDatabaseAnalysisService`, `IDiagramGenerationService` ou `IDiagramVisualizationService`, en indiquant l’identifiant de la contribution.

## Page de connexion

Le bouton **New connection** de la page d’accueil liste les contributions `DatabaseAnalysis` compatibles avec WPF. Le choix d’une contribution ouvre la page renvoyée par `GetConnectionPage`.

La page appartient entièrement au module :

- Elle contient la saisie des paramètres et le bouton de test.
- Sa ressource `DialogActions` fournit les boutons du bas de la fenêtre.
- **Connect** reste désactivé tant que les valeurs saisies n’ont pas été testées avec succès.
- Elle implémente `IConnectionPage`, dont `GetConnectionSettingsJson` renvoie les paramètres saisis.
- Elle ne connaît pas le format des paramètres. Celui-ci appartient au projet d’analyse du module (`SQLite`), jamais à son projet d’interface (`SQLiteWPF`).

À l’ouverture, la page reçoit les paramètres de la connexion, vides pour une nouvelle connexion. À la sortie par **Connect**, l’application copie ces paramètres dans ses `IConnectionSettings`. **Cancel**, la croix et un clic en dehors de la fenêtre n’y changent rien.

`IConnectionSettings` contient aussi :

- `Id` : l’identifiant dans la base de l’application, `null` tant que la connexion n’est pas enregistrée.
- `Name` : le nom affiché à l’utilisateur. Il est vide pour une nouvelle connexion. Le nom par défaut et le contrôle d’unicité viendront avec l’enregistrement.

# Structure et nommage des projets de tests

Les deux vues de Visual Studio doivent être organisées et vérifiées séparément. L’Explorateur de solutions classe les projets de tests. L’Explorateur de tests classe les tests découverts. Dans les deux vues, la nature des tests précède la couche architecturale lorsqu’elle existe.

## Explorateur de solutions et arborescence physique

Le nom d’un projet de tests doit permettre d’identifier le projet testé et la nature des tests, même lorsque les dossiers de la solution sont masqués.

Sous `Code/DezignBaillies/test`, classer les tests par nature, puis reprendre les couches de `src`. Les feuilles de l’arbre représentent les projets. Créer chaque projet avec son premier test et omettre les dossiers vides.

```text
test
├── Architecture
│   └── DezignBaillies.ArchitectureTests
├── Unit
│   ├── Domain
│   │   ├── DezignBaillies.Application.UnitTests
│   │   └── DezignBaillies.Contracts.UnitTests
│   ├── Infrastructure
│   │   └── SettingsJson.UnitTests
│   ├── Interface
│   │   ├── Theming.UnitTests
│   │   └── DezignBaillies.UnitTests
│   └── Bootstrap.UnitTests
├── Integration
│   ├── Domain
│   │   └── DezignBaillies.Application.IntegrationTests
│   ├── Infrastructure
│   │   └── SettingsJson.IntegrationTests
│   └── Interface
│       ├── Theming.IntegrationTests
│       └── DezignBaillies.IntegrationTests
├── EndToEnd
│   └── DezignBaillies.EndToEndTests
└── Support
    └── DezignBaillies.TestSupport
```

## Choisir le projet de destination

| Dossier | Contenu | Nom du projet |
|---|---|---|
| `Unit` | Comportement d’une unité isolée | `<Projet>.UnitTests` |
| `Integration` | Interactions entre composants ou avec une dépendance réelle | `<Projet>.IntegrationTests` |
| `Architecture` | Respect des [règles d’architecture](Architecture.md) de la solution | `DezignBaillies.ArchitectureTests` |
| `EndToEnd` | Parcours utilisateur complet dans l’application | `DezignBaillies.EndToEndTests` |
| `Support` | Utilitaires partagés entre plusieurs projets de tests | `DezignBaillies.TestSupport` |

Pour les tests unitaires et d’intégration, utiliser un seul projet par couple **projet testé et nature de tests**. Remplacer `<Projet>` par le nom exact du fichier de projet de production sans l’extension `.csproj`. La couche détermine le dossier de classement. Ainsi, les tests unitaires de `src/Infrastructure/SettingsJson` appartiennent à `test/Unit/Infrastructure/SettingsJson.UnitTests`.

## Organisation des projets dans la solution

- Reproduire les dossiers physiques de classement dans la solution `.slnx`. Comme `Bootstrap` se trouve directement sous `src`, placer `Bootstrap.UnitTests` directement sous `Unit`.
- Donner le même nom au répertoire du projet, au fichier `.csproj` sans extension et au projet affiché. Dans l’Explorateur de solutions, ajouter le projet directement sous sa couche, sans dossier de solution supplémentaire portant son nom.
- Dans chaque projet de tests, reproduire les sous-dossiers du projet testé à partir de sa racine. Placer les tests d’une classe située à la racine directement à la racine du projet de tests.

## Explorateur de tests

À la racine, afficher un groupe par nature de tests présente dans la solution. Pour les tests unitaires et d’intégration, respecter l’ordre **Nature → Couche → Projet testé → Classe → Méthode**. Chaque niveau correspond à un nœud distinct. Utiliser le nom du projet de production, sans suffixe de test. Ne pas répéter ce nom dans un niveau d’espace de noms.

Pour les tests existants, la vue cible jusqu’aux classes est la suivante. Les méthodes apparaissent sous leur classe.

```text
Architecture
└── DezignBaillies
    ├── BootstrapTests
    ├── DomainTests
    ├── InfrastructureTests
    └── InterfaceTests
Unit
├── Infrastructure
│   └── SettingsJson
│       └── SettingsJsonProcessorTests
└── Interface
    └── Theming
        └── ThemingTests
Integration
└── Infrastructure
    └── SettingsJson
        └── SettingsServiceTests
```

Les tests d’architecture et de bout en bout concernent l’ensemble de l’application. Placer leurs classes sous `Architecture → DezignBaillies` ou `EndToEnd → DezignBaillies`. Pour `Bootstrap`, omettre la couche comme dans `src`. Afficher uniquement les groupes contenant des tests. Les utilitaires de `Support` ne forment aucun groupe.

## Vérification dans Visual Studio

1. Dans l’Explorateur de solutions, développer `test` et comparer les projets présents au premier schéma. Vérifier la correspondance avec les dossiers sur disque.
2. Dans l’Explorateur de tests, attendre la fin de la découverte, effacer les filtres et replier les groupes. Pour les tests du second schéma, seuls `Architecture`, `Unit` et `Integration` doivent apparaître à la racine. Une liste de projets comme `SettingsJson.UnitTests` à la racine est non conforme.
3. Développer chaque branche jusqu’aux méthodes. Vérifier notamment que les deux groupes `SettingsJson` se trouvent respectivement sous `Unit → Infrastructure` et `Integration → Infrastructure`, sans niveau redondant.
4. Consigner séparément le résultat de chaque vérification et celui de l’exécution des tests. Si une vue n’a pas pu être vérifiée ou reproduite, signaler la limite et laisser sa conformité en attente.

## Correspondance avec les anciens noms

| Ancien projet | Projet cible | Fichier de test concerné |
|---|---|---|
| `Infrastructure.Tests` | `SettingsJson.UnitTests` | `SettingsJsonProcessorTests.cs` |
| `Infrastructure.IntegrationTests` | `SettingsJson.IntegrationTests` | `SettingsServiceTests.cs` |
| `Interface.Tests` | `Theming.UnitTests` | `ThemingTests.cs` |
| `Application.Tests` | `DezignBaillies.Application.UnitTests` | Aucun actuellement |
| `Application.IntegrationTests` | `DezignBaillies.Application.IntegrationTests` | Aucun actuellement |
| `Architecture` | `DezignBaillies.ArchitectureTests` | Ensemble des tests d’architecture |

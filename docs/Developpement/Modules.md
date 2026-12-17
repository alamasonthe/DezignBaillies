# Description et chargement des modules

Un module regroupe les fonctionnalités propres à un moteur de base de données ou à un format de schéma. Chaque fonctionnalité constitue une **contribution** que l’application appelle indépendamment, au moment où elle en a besoin.

Par exemple, le module SQLite fournit une contribution pour sélectionner le fichier de base de données dans WPF et une autre pour en extraire le schéma.

## Types de modules

L’énumération `ModuleType` définit les types de modules reconnus par l’application.

```csharp
public enum ModuleType
{
    DbProvider,
    SchemaProvider
}
```

| Type | Rôle | Exemples |
|---|---|---|
| `DbProvider` | Paramétrer la connexion à une base et extraire ses métadonnées pour construire le modèle commun. | SQLite, SQL Server, PostgreSQL |
| `SchemaProvider` | Créer une représentation graphique à partir du modèle commun, l’afficher et l’exporter dans le format choisi. | Draw.io, Mermaid |

Chaque type possède une interface qui définit les contributions attendues. Cette interface sert de référence pour vérifier la conformité du module. L’ajout d’un type de module implique d’étendre `ModuleType` et d’associer la nouvelle valeur à son interface.

## Déclaration dans `module.json`

Le fichier `module.json` décrit le module et ses contributions. Le champ obligatoire `type` contient le nom d’une valeur de `ModuleType`. Dans la liste `contributions`, le champ `interfaceType` identifie le contrat de chaque contribution.

Extrait de la déclaration prévue pour SQLite

```json
{
  "name": "SQLite 3.x",
  "type": "DbProvider",
  "assembly": "SQLite.dll",
  "contributions": [
    {
      "interfaceType": "IDatabaseSchemaExtractor",
      "className": "SQLite.SchemaExtractor",
      "active": true
    },
    {
      "interfaceType": "IWpfConnection",
      "assembly": "SQLiteWPF.dll",
      "className": "SQLiteWPF.Connection",
      "active": true
    }
  ]
}
```

## Chargement au démarrage

L’application traite chaque fichier `module.json` découvert. Le type déclaré détermine l’interface à utiliser pour vérifier la liste des contributions.

```text
Découverte des fichiers module.json
                │
                ▼
Désérialisation des métadonnées
                │
                ▼
Identification du ModuleType
                │
                ▼
Vérification de conformité des contributions
                │
        ┌───────┴────────┐
     Conforme       Non conforme
        │                │
        ▼                ▼
Ajout au catalogue   Module écarté
```

Si le type est absent ou inconnu, l’application écarte le module et poursuit le traitement des autres fichiers.

## Consultation du catalogue

L’interface utilisateur filtre les modules conformes par type pour proposer deux choix indépendants. Les `DbProvider` alimentent la liste des moteurs de base de données disponibles. Les `SchemaProvider` alimentent la liste des formats de schéma disponibles.

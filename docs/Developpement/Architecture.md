# Architecture hexagonale de Désign’Baillies

## Modèle commun et modules envisagés

Le cœur de l’application définit un modèle commun de schéma et les cas d’usage qui l’exploitent. Il communique avec les modules par des ports, c’est-à-dire des interfaces qui permettent de brancher différents adaptateurs sans modifier le modèle commun.

- **Modules de lecture des bases de données.** Chaque module lit les métadonnées d’un moteur et les convertit vers le modèle commun. SQL Server est un premier candidat.
- **Modules de génération de schémas.** Chaque module transforme le modèle commun en un format de sortie. Le fichier Draw.io (`.drawio`) est un premier candidat.
- **Interface de navigation.** Elle s’appuie sur les cas d’usage de l’application pour afficher le schéma et permettre d’explorer les relations entre les tables.

## Règles d’architecture

Ce document constitue le cahier des charges des tests d’architecture.

> **Toute dépendance est interdite sauf si ce document l’autorise explicitement.**

## Périmètre

Les règles couvrent les projets de production sous `src/`. Chaque projet appartient à
`Domain`, `Interface`, `Infrastructure` ou `Bootstrap` selon son emplacement.
`Contracts` désigne le projet `Domain/DezignBaillies.Contracts`.

Les autorisations s’appliquent aux références directes entre projets et à
l’utilisation des types d’un autre projet, même accessibles par transitivité.
Une autorisation ne crée aucune obligation de référence.
Les projets de test, les packages NuGet et le framework .NET sont hors périmètre.

## Dépendances autorisées

La ligne indique le projet source. La colonne indique la destination.
Chaque case concerne deux projets distincts.

| Source                  | Domain · Contracts | Domain · autres projets | Interface         | Infrastructure | Bootstrap |
| ----------------------- |:------------------:|:-----------------------:|:-----------------:|:--------------:|:---------:|
| Domain · Contracts      | —                  | Non                     | Non               | Non            | Non       |
| Domain · autres projets | Oui                | Oui                     | Non               | Non            | Non       |
| Interface               | Oui                | Non                     | Exception INT-001 | Non            | Oui       |
| Infrastructure          | Oui                | Non                     | Non               | Non            | Non       |
| Bootstrap               | Oui                | Oui                     | Non               | Oui            | —         |

Une flèche va du projet qui utilise une dépendance vers la destination autorisée.
Le schéma regroupe les projets par catégorie. Les liens internes à Domain sont
détaillés dans la matrice.

```mermaid
flowchart TB
    UI["Projets d'Interface"] --> B["Bootstrap"]
    B --> I["Projets d'Infrastructure"]
    subgraph D["Domain"]
        C["Contracts"]
        A["Projets de Domain"]
    end
    UI --> C
    B --> C
    B --> A
    I --> C
    A --> C
```

### Domain

- **DOM-001** — Contracts ne peut référencer aucun autre projet.
- DOM-002 - Les autres projets de Domain peuvent uniquement référencer des projets de Domain.

### Interface

- **INT-001** — Un projet d’Interface peut uniquement référencer Bootstrap et Contracts. Seule l’application WPF `DezignBaillies` peut également référencer `Theming` pour charger les ressources et services de thème.

### Infrastructure

- **INF-001** — Un projet d’Infrastructure peut uniquement référencer Contracts.
- **INF-002** — Deux projets d’Infrastructure ne peuvent pas se référencer.

### Bootstrap

- **BST-001** — Bootstrap peut référencer Contracts, les autres projets de Domain et les projets d’Infrastructure.
- **BST-002** — Bootstrap ne peut référencer aucun projet d’Interface.

## Composition des services

Le projet qui contient l’implémentation détermine qui doit l’associer à son contrat.

| Règle   | Emplacement de l’implémentation | Responsable de l’enregistrement                         |
| ------- | ------------------------------- | ------------------------------------------------------- |
| CMP-001 | Interface                       | Le projet d’Interface qui contient cette implémentation |
| CMP-002 | Domain                          | Bootstrap                                               |
| CMP-003 | Infrastructure                  | Bootstrap                                               |

Pour lire et enregistrer les paramètres, les classes consommatrices demandent `DezignBaillies.Contracts.Interfaces.ISettingsService`
dans leur constructeur. Bootstrap associe ce contrat à
`DezignBaillies.Application.Services.SettingsService`. Ce service délègue
les six opérations à `DezignBaillies.Contracts.CrossCutting.ISettingsService`, que Bootstrap associe à `SettingsJson.SettingsService`.
L’interface WPF peut enregistrer sa propre fenêtre `MainWindow`. Elle ne peut
ni instancier ni enregistrer les services de paramètres.

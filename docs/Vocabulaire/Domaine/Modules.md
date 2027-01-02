# Modules

Cette catégorie décrit ce qui permet d’ajouter des fonctions à l’application sans modifier son code.

## Notions principales

| Terme | Définition |
| --- | --- |
| `Module` | Ensemble livré à part, qui regroupe une ou plusieurs contributions. |
| `Contribution` | Fonction qu’un module apporte à l’application. Elle a un identifiant unique et un type. |
| `Catalog` | Ensemble des contributions disponibles dans l’application, retrouvées par leur identifiant. |
| `CatalogEntry` | Contribution présente dans le catalog, avec le module qui l’apporte. |

## Types de contribution

| Terme | Définition |
| --- | --- |
| `DatabaseAnalysis` | Se connecte à une base et lit sa structure. |
| `DiagramGeneration` | Transforme la structure d’une base en diagramme, sous forme de texte. |
| `DiagramVisualization` | Affiche un diagramme déjà généré. |
| `SqlSyntax` | Décrit un dialecte SQL, vérifie un script et écrit des scripts et des requêtes. |
| `SqlExecution` | Exécute une requête de lecture dans une base. |

## Description et chargement

| Terme | Définition |
| --- | --- |
| `Manifest` | Fichier `module.json` qui décrit un module et ses contributions. |
| `EntryPoint` | Classe d’une DLL par laquelle l’application crée une contribution. |
| `InterfaceType` | Technologie d’interface d’une application ou d’un point d’entrée, par exemple `Wpf`. |
| `Format` | Format d’un diagramme, par exemple `drawio`. Il relie une contribution qui génère à une contribution qui affiche. |
| `Dialect` | Variante du langage SQL, par exemple `tsql`. Il relie l’analyse d’une base à une syntaxe. |
| `LoadStatus` | Résultat du chargement : `Loaded`, `NotLoaded` ou `NotCompatible`. |
| `LoadReport` | Résultat du chargement de tous les modules. |
| `ConnectionPage` | Page d’un module où l’utilisateur nomme une base et saisit les réglages de sa connexion. |

[Retour au vocabulaire](../index.md)

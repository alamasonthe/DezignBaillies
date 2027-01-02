# Tooling

Cette catégorie décrit les outils de Dézign’Baillies qui aident l’utilisateur à parcourir et à découvrir une base. Chacun est rattaché à une [`Database`](Database.md).

## Lire une base

| Terme | Définition |
| --- | --- |
| `Analysis` | Lecture de la structure d’une base. Le résultat est enregistré et se consulte sans nouvelle connexion. |
| `Reading` | Degré de lecture d’une partie de la structure : `Complete`, `Partial` ou `NotRead`. |
| `Documentation` | Description d’une base entière : sa structure et ce que cette structure implique. |
| `Export` | Enregistrement d’un objet de la solution dans un fichier ou un dossier, au format `Html`, `Markdown` ou `Json`. |

## Parcourir une base

| Terme | Définition |
| --- | --- |
| `Diagram` | Dessin des tables d’une base et des clés étrangères qui les relient. |
| `Exploration` | Parcours de l’utilisateur, de table en table, à partir d’une ou de plusieurs tables. |
| `Perspective` | Liste de tables choisies par l’utilisateur pour comprendre un sujet. |
| `Favorite` | Colonne que l’utilisateur met en avant, pour toute la base ou pour une perspective. |
| `DiagramLayout` | Disposition des tables dans un diagramme : `Horizontal` ou `Vertical`. |
| `ColumnDisplay` | Choix des colonnes que les tables d’un diagramme montrent. |
| `ColumnMark` | Marque posée sur une colonne dans un diagramme, par exemple celle d’une favorite. |

## Comparer deux bases

| Terme | Définition |
| --- | --- |
| `Comparison` | Mise en parallèle des structures de deux bases, à partir de leurs dernières analyses. |
| `Difference` | Objet qui n’est pas le même dans les deux bases, ou qui ne peut pas être comparé. |
| `Migration` | Ensemble des changements qui rendent une base conforme à l’autre, pour les différences choisies. L’utilisateur en obtient le script, que l’application n’exécute pas. |

[Retour au vocabulaire](../index.md)

# Désign'Baillies

Désign'Baillies est une application qui charge la structure d'une base de données et en construit le schéma. Ce schéma décrit les tables, leurs colonnes (champs), leurs clés primaires (PK) et leurs clés étrangères (FK). L’interface permet de parcourir les tables, de consulter leurs colonnes et de suivre les relations entre elles.

## Architecture hexagonale

Le cœur de l’application définit un modèle commun de schéma et les cas d’usage qui l’exploitent. Il communique avec les modules par des ports, c’est-à-dire des interfaces qui permettent de brancher différents adaptateurs sans modifier le modèle commun.

- **Modules de lecture des bases de données.** Chaque module lit les métadonnées d’un moteur et les convertit vers le modèle commun. SQL Server est un premier candidat.
- **Modules de génération de schémas.** Chaque module transforme le modèle commun en un format de sortie. Le fichier Draw.io (`.drawio`) est un premier candidat.
- **Interface de navigation.** Elle s’appuie sur les cas d’usage de l’application pour afficher le schéma et permettre d’explorer les relations entre les tables.

## Premier parcours envisagé

Charger la structure d’une base SQL Server, explorer ses tables et leurs relations dans l’interface, puis exporter le même schéma au format Draw.io.

## Tests

- [Structure et nommage des projets de tests](Tests.md)
- [Règles vérifiées par les tests d’architecture](Architecture.md)

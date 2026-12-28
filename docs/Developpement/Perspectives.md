# Perspectives : explorer une grande base

Avec plus de 300 tables, le diagramme d’une base entière est illisible. Une perspective est une liste de tables choisies pour comprendre un sujet. On la compose en explorant : on part d’une table ou d’une vue SQL, on avance de voisine en voisine, on garde les tables utiles, puis on enregistre.

L’application montre le réel. Seuls les liens définis dans la base sont dessinés, et l’utilisateur ne peut pas en créer. Le mot **View** reste réservé aux vues SQL.

## Avancement

| Incrément | État |
|---|---|
| 1. Partir d’une table | Fait |
| 2. Régler les niveaux dans la barre d’action | Fait |
| 3. Ouvrir une grande base sur l’exploration | Fait |
| 4. Explorer en cliquant dans le diagramme | Fait |
| 5. Garder des tables | À faire |
| 6. Enregistrer et rouvrir une perspective | À faire |
| 7. Gérer les perspectives | À faire |
| 8. Partir d’une vue SQL Server | À faire |
| 9. Partir d’une vue SQLite | À faire |

## Interaction : explorer ou garder

Une table affichée est dans l’un de ces deux états :

- **De passage** : l’exploration l’a amenée. Elle disparaît quand on repart d’une autre table.
- **Gardée** (*Kept*) : l’utilisateur l’a choisie. Elle reste affichée, avec un contour marqué, et fera partie de la perspective.

| Geste | Effet |
|---|---|
| Clic sur une table du diagramme | **Explorer** : ses voisines directes s’ajoutent |
| Nouveau clic sur la même table | Les voisines qu’elle a amenées se replient, sauf les tables gardées et celles amenées aussi par une autre table |
| Clic sur la **coche** dans le titre de la table | **Garder** la table, ou ne plus la garder |
| Glisser | Déplacer le diagramme, comme aujourd’hui. Un clic n’est reconnu que si la souris n’a pas bougé |
| Clic sur un nom dans le panneau | Repartir de cette table, avec le nombre de niveaux choisi. Les tables gardées restent |
| Case à cocher dans le panneau | Même effet que la coche du diagramme |

- La coche est visible au survol, et toujours visible sur une table gardée. Pas de Ctrl+clic ni de double-clic comme seul moyen : ils ne se devinent pas.
- **Save as perspective** enregistre seulement les tables gardées.
- La coche et le contour sont ajoutés par le visualiseur, jamais dans le fichier enregistré par **Save**.
- En mode base entière, un clic n’explore pas : tout est déjà affiché. La coche reste disponible.
- Après un clic, la table cliquée reste au même endroit de l’écran, même si les autres tables sont replacées.

## Principe technique

Une liste de tables donne une structure réduite, avec seulement les clés étrangères entre elles. Elle passe au générateur actuel. Changer de tables ne relance pas l’analyse.

Pour le clic, le visualiseur doit prévenir l’application. Le contrat `IDiagramVisualization` évolue, sans rien connaître de Draw.io : table cliquée, table à garder, tables gardées à marquer, et nouveau diagramme montré dans le même visualiseur, sans page blanche. Le générateur doit identifier chaque table dans le diagramme. Un visualiseur qui ne sait pas le faire reste utilisable avec le panneau.

## Réglages

Section `DezignBaillies` de `settings.json`, lue avec `ISettingsService`. Une valeur absente ou invalide reprend la valeur par défaut.

| Clé | Défaut | Rôle | Incrément |
|---|---|---|---|
| `NeighborLevels` | `"2"` | Niveaux proposés à l’ouverture d’une base, de 1 à 5. La barre d’action les change ensuite pour cette base, sans modifier le réglage | 1 |
| `DiagramLayout` | `"Horizontal"` | Disposition à l’ouverture d’une base : `Horizontal` ou `Vertical`. La barre d’action la change ensuite pour cette base | 2 |
| `ShowTypes` | `"true"` | Affiche le type des colonnes à l’ouverture d’une base. La barre d’action le change ensuite pour cette base | 2 |
| `FullDiagramTableLimit` | `"50"` | Nombre de tables au-delà duquel la page s’ouvre sur l’exploration | 3 |

Un clic dans le diagramme ajoute toujours un seul niveau, pour avancer pas à pas.

## Les incréments

### 1. Partir d’une table
- Panneau à gauche : liste des tables avec recherche, et **Entire database** en haut. Un clic sur un nom dessine la table et ses voisines.
- **À tester :** choisir une table, vérifier les tables et les liens, revenir à la base entière, enregistrer avec **Save**.

### 2. Régler les niveaux dans la barre d’action
- **Levels** change la profondeur. Le nombre de tables affichées est visible. **Analyze** garde le choix en cours. Si la table a disparu, un message le dit.
- **Horizontal** remplit la largeur de l’écran, **Vertical** garde une colonne par rang. **Types** affiche ou masque le type des colonnes. Les deux redessinent sans relancer l’analyse.
- **À tester :** passer de 1 à 3 niveaux, changer la disposition, masquer les types, relancer **Analyze**.

### 3. Ouvrir une grande base sur l’exploration
- Au-delà de la limite, aucun diagramme n’est généré : la page invite à choisir une table. **Entire database** reste à un clic.
- **Analyze** garde le choix en cours. Sans choix, ou si la table choisie a disparu, l’invitation reste affichée.
- **Levels**, la disposition, **Types** et **Save** sont désactivés tant que rien n’est choisi.
- **À tester :** une petite base s’ouvre comme aujourd’hui. Baisser la limite pour voir l’autre cas.

### 4. Explorer en cliquant dans le diagramme
- Clic pour ajouter les voisines directes, nouveau clic pour les replier.
- Au survol, un cadre et le curseur montrent les tables qui ont quelque chose à ajouter ou à replier. Les tables ajoutées sont entourées pendant 3 secondes.
- Replier une table retire aussi ce que ses voisines avaient déplié, si rien d’autre ne les amène.
- **Analyze**, la disposition et **Types** gardent les tables dépliées. Un autre départ ou un autre niveau repart de zéro.
- **À tester :** avancer de table en table, replier, déplacer le diagramme sans explorer par erreur.

### 5. Garder des tables
- Coche dans le titre des tables, case dans le panneau, contour des tables gardées et leur nombre.
- **À tester :** garder des tables depuis plusieurs points de départ, puis en retirer.

### 6. Enregistrer et rouvrir une perspective
- Nom unique dans la base. Les perspectives apparaissent dans le panneau, au-dessus des tables.
- Migration : `Perspectives` et `PerspectiveTables`. Les tables sont retrouvées par schéma et nom, car `SaveStructureAsync` recrée leurs identifiants à chaque analyse.
- **À tester :** enregistrer, fermer l’application, rouvrir, relancer **Analyze**.

### 7. Gérer les perspectives
- Modifier les tables, renommer, supprimer avec confirmation. Une table disparue de la base est signalée et reste dans la perspective.
- **À tester :** chaque action, puis une table supprimée dans une base de test.

### 8. Partir d’une vue SQL Server
- L’analyse lit `sys.sql_expression_dependencies` et suit les vues qui utilisent d’autres vues. `IView` reçoit ses tables, avec une migration.
- Les vues sont dans le panneau. Un clic dessine leurs tables et les liens définis entre elles. On peut ensuite explorer, garder et enregistrer comme pour une table.
- **À tester :** **Analyze**, clic sur chacune des trois vues de la base de test, puis enregistrement d’une perspective.

### 9. Partir d’une vue SQLite
- SQLite n’a pas de catalogue de dépendances. Première action : vérifier que son mécanisme d’autorisation donne les tables lues par une vue. Sinon, revenir vers François avant de coder autre chose.
- **À tester :** la même chose avec une base SQLite.

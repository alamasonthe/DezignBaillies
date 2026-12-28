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
| 5. Créer et enregistrer une perspective | Fait |
| 6. Ouvrir une perspective | Fait |
| 7. Modifier, renommer, supprimer | Fait |
| 8. Partir d’une vue SQL Server | À faire |
| 9. Partir d’une vue SQLite | À faire |

## Interaction : explorer et composer

Un clic explore toujours. On compose une perspective à côté, dans l’onglet **Perspectives** du panneau de gauche.

| Geste | Effet |
|---|---|
| Clic sur une table du diagramme | **Explorer** : ses voisines directes s’ajoutent |
| Nouveau clic sur la même table | Les voisines qu’elle a amenées se replient, sauf celles amenées aussi par une autre table |
| Clic sur un nom dans l’onglet **Tables** | Repartir de cette table, avec le nombre de niveaux choisi. Pendant la création ou la modification, les tables de la perspective restent affichées |
| Glisser | Déplacer le diagramme |
| **New perspective** | Ouvrir la liste : nom en haut, tables en dessous, **Save perspective** et **Cancel** en bas |
| Stylo, à droite d’une perspective | Ouvrir la même liste, avec son nom et ses tables. La perspective est dessinée si elle ne l’est pas |
| Corbeille, à droite d’une perspective | La supprimer, après confirmation |
| Glisser une table du diagramme, pendant la création ou la modification | L’ajouter à la liste. Glisser le fond déplace toujours le diagramme |
| Glisser une ligne de l’onglet **Tables**, pendant la création ou la modification | L’ajouter : l’onglet **Perspectives** s’ouvre pendant le glissement |
| **+** sur une ligne de l’onglet **Tables**, pendant la création ou la modification | L’ajouter, à la souris ou au clavier. Une coche la remplace : un clic dessus retire la table |
| Corbeille d’une table | Retirer la table de la liste, jamais de la base |

- Pendant la création ou la modification, le diagramme contient toujours les tables de la liste, en plus de ce qui est exploré. Une table ajoutée apparaît tout de suite, avec ses liens.
- Une table retirée quitte le diagramme, sauf si l’exploration l’amène encore.
- **Cancel** redessine la perspective telle qu’elle était enregistrée. Pour une nouvelle perspective, ce qui était exploré reste affiché.
- Les tables de la liste sont entourées dans le diagramme. Le contour n’est jamais dans le fichier enregistré par **Save**.
- Une table n’est ajoutée qu’une fois. La liste reste ouverte quand on explore ou qu’on relance **Analyze**.
- **Cancel**, le retour aux bases et la fermeture de l’application demandent une confirmation si une modification serait perdue. La touche Entrée annule.
- Après un clic, la table cliquée reste au même endroit de l’écran, même si les autres tables sont replacées.

## Principe technique

Une liste de tables donne une structure réduite, avec seulement les clés étrangères entre elles. Elle passe au générateur actuel. Changer de tables ne relance pas l’analyse.

Le visualiseur prévient l’application d’un clic ou d’un glissement avec `IExplorableViewer`, sans rien connaître de Draw.io. Un visualiseur qui ne sait pas le faire reste utilisable avec le panneau.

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

### 5. Créer et enregistrer une perspective
- Nom unique dans la base et au moins une table. Sinon, **Save perspective** est désactivé et la raison est affichée.
- **Save perspective** ferme la liste et dessine seulement ces tables, avec les liens entre elles. Un clic permet ensuite d’explorer, sans modifier la perspective.
- Les tables sont enregistrées par schéma et nom, car chaque analyse recrée leurs identifiants.
- **À tester :** ajouter depuis le diagramme, depuis l’onglet **Tables** et avec **+**, retirer, enregistrer.

### 6. Ouvrir une perspective
- Un clic sur son nom la dessine, comme pour une table. Le nombre de tables disparues de la base est indiqué, par exemple « 5 tables, 2 missing ».
- **À tester :** fermer l’application, rouvrir, choisir la perspective, relancer **Analyze**.

### 7. Modifier, renommer, supprimer
- Le stylo et la corbeille sont toujours visibles, à droite du nom.
- Pendant une modification, la liste des perspectives est masquée : une seule perspective est modifiée à la fois.
- **Save perspective** remplace le nom et les tables en une seule transaction, puis dessine le résultat.
- Une table disparue de la base reste dans la perspective avec la mention « missing ». Seul l’utilisateur la retire.
- Supprimer la perspective affichée ramène à l’ouverture de la base : le diagramme entier, ou l’invitation à choisir une table au-delà de la limite. Les tables de la base ne changent jamais.
- Le diagramme suit la liste pendant l’édition.
- **À tester :** ajouter, retirer, renommer, annuler, supprimer, puis une table supprimée dans une base de test.

### 8. Partir d’une vue SQL Server
- L’analyse lit `sys.sql_expression_dependencies` et suit les vues qui utilisent d’autres vues. `IView` reçoit ses tables, avec une migration.
- Les vues sont dans le panneau. Un clic dessine leurs tables et les liens définis entre elles. On peut ensuite explorer et créer une perspective comme pour une table.
- **À tester :** **Analyze**, clic sur chacune des trois vues de la base de test, puis enregistrement d’une perspective.

### 9. Partir d’une vue SQLite
- SQLite n’a pas de catalogue de dépendances. Première action : vérifier que son mécanisme d’autorisation donne les tables lues par une vue. Sinon, revenir vers François avant de coder autre chose.
- **À tester :** la même chose avec une base SQLite.

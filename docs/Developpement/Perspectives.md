# Perspectives : explorer une grande base

Avec plus de 300 tables, le diagramme d’une base entière est illisible. Une perspective est une liste de tables choisies pour comprendre un sujet. On la compose en explorant : on part d’une table ou d’une vue SQL, on avance de voisine en voisine, on garde les tables utiles, puis on enregistre.

L’application montre le réel. Seuls les liens définis dans la base sont dessinés, et l’utilisateur ne peut pas en créer. Le mot **View** reste réservé aux vues SQL.

## Avancement

| Incrément | État |
|---|---|
| 1. Partir d’une table | Fait |
| 2. Régler l’affichage dans la barre d’action | Fait |
| 3. Ouvrir une grande base sur l’exploration | Fait |
| 4. Explorer en cliquant dans le diagramme | Fait |
| 5. Créer et enregistrer une perspective | Fait |
| 6. Ouvrir une perspective | Fait |
| 7. Modifier, renommer, supprimer | Fait |
| 8. Partir d’une vue SQL Server | Fait |
| 9. Partir d’une vue SQLite | Fait |
| 10. Partir d’une procédure stockée | Fait |
| 11. Partir d’une fonction | Fait |
| 12. Voir ce qui utilise une table | Fait |
| 13. Lire le SQL à côté du diagramme | Fait |
| 14. Colorer le SQL | À tester |
| 15. Explorer une base PostgreSQL | À tester |
| 16. Alléger la barre d’action | Fait |
| 17. Masquer toutes les colonnes | Fait |
| 18. Montrer seulement les clés | Fait |
| 19. Colonnes favorites | Fait |
| 20. Colonnes favorites d’une perspective | Fait |
| 21. Montrer les colonnes utilisées | Fait |
| 22. Partager les réglages d’affichage entre plusieurs bases | Fait |

## Interaction : explorer et composer

Un clic explore toujours. On compose une perspective à côté, dans le bloc **My perspectives** du panneau de gauche.

| Geste | Effet |
|---|---|
| Clic sur une table du diagramme | **Explorer** : ses voisines directes s’ajoutent. |
| Nouveau clic sur la même table | Les voisines qu’elle a amenées se replient, sauf celles amenées aussi par une autre table |
| Clic sur un nom dans le groupe **Tables** | Repartir de cette table et de ses voisines directes. Pendant la création ou la modification, les tables de la perspective restent affichées |
| Clic sur un nom dans le groupe **Views** | Afficher les tables utilisées par la vue, même à travers d’autres vues ou des fonctions. Pendant la création ou la modification, les tables de la perspective restent affichées |
| Clic sur un nom dans le groupe **Procedures** | La même chose avec les tables utilisées par la procédure, même à travers des vues, des fonctions ou d’autres procédures |
| Clic sur un nom dans le groupe **Functions** | La même chose avec les tables utilisées par la fonction |
| Glisser | Déplacer le diagramme |
| **New**, dans le bloc **My perspectives** | Ouvrir la liste : nom en haut, tables en dessous, **Save perspective** et **Cancel** en bas |
| Stylo, à droite d’une perspective | Ouvrir la même liste, avec son nom et ses tables. La perspective est dessinée si elle ne l’est pas |
| Corbeille, à droite d’une perspective | La supprimer, après confirmation |
| Glisser une table du diagramme, pendant la création ou la modification | L’ajouter à la liste. Glisser le fond déplace toujours le diagramme |
| Glisser une ligne du groupe **Tables** sur le bloc **My perspectives**, pendant la création ou la modification | L’ajouter |
| **+** sur une ligne du groupe **Tables**, pendant la création ou la modification | L’ajouter, à la souris ou au clavier. Une coche la remplace : un clic dessus retire la table |
| **+** sur une ligne du groupe **Views**, **Procedures** ou **Functions**, pendant la création ou la modification | Ajouter toutes ses tables. La coche apparaît quand elles y sont toutes : un clic dessus les retire, même si une autre ligne les utilise |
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

Section `DezignBaillies` de `settings.json`, lue avec `ISettingsStorage`. Une valeur absente ou invalide reprend la valeur par défaut.

| Clé | Défaut | Rôle | Incrément |
|---|---|---|---|
| `DiagramLayout` | `"Horizontal"` | Disposition d’une base dont l’affichage n’a jamais été changé : `Horizontal` ou `Vertical`. La barre d’action enregistre ensuite celle de la base | 2 |
| `ShowTypes` | `"true"` | Affiche le type des colonnes à l’ouverture d’une base. La barre d’action le change ensuite pour cette base | 2 |
| `ColumnDisplay` | `"All"` | Colonnes montrées à l’ouverture d’une base : `All`, `Keys`, `KeysAndFavorites`, `KeysAndAllFavorites`, `KeysAndUsedColumns` ou `None`. La barre d’action les change ensuite pour cette base | 17 |
| `FullDiagramTableLimit` | `"50"` | Nombre de tables au-delà duquel la page s’ouvre sur l’exploration | 3 |

## Les incréments

### 1. Partir d’une table
- Panneau à gauche : liste des tables avec recherche. **Entire database** est le premier bouton de la barre du diagramme. Un clic sur un nom dessine la table et ses voisines.
- **À tester :** choisir une table, vérifier les tables et les liens, revenir à la base entière, enregistrer avec **Save**.

### 2. Régler l’affichage dans la barre d’action
- Un réglage **Levels**, de 1 à 5 niveaux de voisines, a existé puis a été supprimé : au-delà d’un niveau, trop de tables apparaissaient. L’application montre partout les voisines directes.
- Le nombre de tables affichées est visible en haut à droite du diagramme. **Analyze** garde le choix en cours. Si la table a disparu, un message le dit.
- **Horizontal** remplit la largeur de l’écran, **Vertical** garde une colonne par rang. Deux boutons joints les choisissent ; celui de la disposition actuelle est allumé. **Types** affiche ou masque le type des colonnes. Les deux redessinent sans relancer l’analyse.
- **À tester :** changer la disposition, masquer les types, relancer **Analyze**.

### 3. Ouvrir une grande base sur l’exploration
- Au-delà de la limite, aucun diagramme n’est généré : la page invite à choisir une table. **Entire database** reste à un clic.
- **Analyze** garde le choix en cours. Sans choix, ou si la table choisie a disparu, l’invitation reste affichée.
- La disposition, **Types** et **Save** sont désactivés tant que rien n’est choisi.
- **À tester :** une petite base s’ouvre comme aujourd’hui. Baisser la limite pour voir l’autre cas.

### 4. Explorer en cliquant dans le diagramme
- Clic pour ajouter les voisines directes, nouveau clic pour les replier.
- Au survol, un cadre et le curseur montrent les tables qui ont quelque chose à ajouter ou à replier. Les tables ajoutées sont entourées pendant 3 secondes.
- Replier une table retire aussi ce que ses voisines avaient déplié, si rien d’autre ne les amène.
- **Analyze**, la disposition et **Types** gardent les tables dépliées. Un autre départ repart de zéro. La table de départ se replie comme les autres.
- **À tester :** avancer de table en table, replier, déplacer le diagramme sans explorer par erreur.

### 5. Créer et enregistrer une perspective
- Nom unique dans la base et au moins une table. Sinon, **Save perspective** est désactivé et la raison est affichée.
- **Save perspective** ferme la liste et dessine seulement ces tables, avec les liens entre elles. Un clic permet ensuite d’explorer, sans modifier la perspective.
- Les tables sont enregistrées par schéma et nom, car chaque analyse recrée leurs identifiants.
- **À tester :** ajouter depuis le diagramme, depuis le groupe **Tables** et avec **+**, retirer, enregistrer.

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
- Le groupe **Views** apparaît seulement si l’analyse a trouvé des vues. Un seul groupe est ouvert à la fois. La recherche **Search everything** porte sur tous les groupes et sur les perspectives.
- Un clic dessine les tables de la vue et les liens définis entre elles, sans leurs voisines. Un clic dans le diagramme permet ensuite d’explorer.
- Le parcours suit les vues utilisées par la vue, à n’importe quelle profondeur. Chaque table apparaît une fois.
- **Analyze** garde la vue choisie et relit ses tables. Si elle a disparu, un message le dit.
- Une vue sans table, par exemple une constante, est atténuée. Un clic montre seulement son SQL. Son infobulle donne la raison.
- Une vue dont les tables ne sont pas connues est atténuée aussi, et un texte l’explique au-dessus de la liste. **Analyze** est proposé seulement si la base a été analysée avant cette version. Sinon, l’infobulle de la vue donne la raison, par exemple une permission SQL Server manquante ou une table disparue.
- **À tester :** **Analyze**, clic sur plusieurs vues, exploration, puis ajout d’une vue à une perspective avec **+**.

### 9. Partir d’une vue SQLite
- SQLite n’a pas de catalogue de dépendances. Quand il prépare une requête sur la vue, il demande l’autorisation de lire chaque table : le module note ces tables. La requête n’est jamais exécutée.
- Une vue que SQLite ne peut pas préparer est atténuée, avec la raison donnée par SQLite. C’est le cas si une table a disparu, ou si la vue utilise une fonction ajoutée par un autre outil.
- **À tester :** la même chose avec une base SQLite.

### 10. Partir d’une procédure stockée
- Le groupe **Procedures** apparaît seulement si l’analyse a trouvé des procédures. Il se comporte comme **Views** : même recherche, même clic, même **+**. SQLite n’a pas de procédures, donc pas de groupe.
- Le parcours suit les vues utilisées et les procédures appelées, à n’importe quelle profondeur, même si une procédure s’appelle elle-même. Les tables lues et modifiées sont affichées.
- Une procédure sans table connue est atténuée. Son infobulle donne la raison.
- **Limite :** le SQL dynamique est invisible pour SQL Server. Une procédure qui en utilise peut avoir d’autres tables, sans que l’application puisse le signaler.
- **À tester :** **Analyze**, clic sur plusieurs procédures, exploration, puis ajout d’une procédure à une perspective avec **+**.

### 11. Partir d’une fonction
- Le groupe **Functions** apparaît seulement si l’analyse a trouvé des fonctions. Il se comporte comme **Views** et **Procedures**. Les fonctions de SQLite ne sont pas dans la base, donc il n’a pas ce groupe.
- Une vue ou une procédure affiche aussi les tables lues par les fonctions qu’elle utilise. Il faut relancer **Analyze** une fois sur les bases déjà analysées.
- Beaucoup de fonctions ne lisent aucune table, par exemple un calcul. Elles sont atténuées, avec la raison dans l’infobulle.
- **Limite :** SQL Server ne connaît pas les tables lues par une fonction écrite en .NET. Une vue qui en utilise une peut avoir d’autres tables : seul le journal le signale.
- Pendant l’édition d’une perspective, le nombre de ses tables est dans le titre du bloc.
- **À tester :** **Analyze**, clic sur une fonction, puis sur une vue et une procédure qui en utilisent.

### 12. Voir ce qui utilise une table
- Dans le groupe **Tables**, une icône et un nombre indiquent combien de vues, de procédures et de fonctions utilisent la table. Sans utilisation connue, il n’y a pas d’icône. Pendant l’édition d’une perspective, **+** ou la coche prend cette place.
- Un clic sur l’icône remplace la liste des objets par « Used by » et le nom de la table. Le diagramme ne change pas. La flèche ramène aux tables, avec la même recherche et la même position.
- « through X » indique que l’objet n’utilise pas la table lui-même : X est l’objet qu’il utilise pour l’atteindre. Le chemin le plus court est gardé. À longueur égale, les vues passent avant les procédures, puis les fonctions. Un objet qui utilise la table des deux façons est affiché sans « through ».
- Un clic sur un objet dessine ses tables, comme depuis son groupe. La liste reste ouverte.
- Si les tables de certains objets ne sont pas connues, un texte donne leur nombre au-dessus des tables et dans la liste : une table sans icône est peut-être utilisée.
- **Analyze** met la liste à jour. Elle se ferme si plus rien n’utilise la table.
- **Limite :** pour une vue SQLite, seules les tables sont connues, pas les vues traversées. « through » n’apparaît donc jamais.
- **À tester :** clic sur l’icône de plusieurs tables, clic sur un objet, retour, puis édition d’une perspective.

### 13. Lire le SQL à côté du diagramme
- Un panneau à droite montre le SQL de la vue, de la procédure ou de la fonction affichée, avec ses numéros de ligne. Le texte peut être sélectionné et copié, pas modifié. C’est celui de la dernière analyse.
- Une vue, une procédure ou une fonction sans diagramme peut aussi être choisie : son SQL est affiché, et la raison remplace le diagramme.
- Pour une table, une perspective ou la base entière, le panneau laisse sa place au diagramme. Il revient avec l’objet suivant, sauf si l’utilisateur l’a masqué.
- Si le SQL ne peut pas être lu, par exemple parce qu’il est chiffré, un texte le dit.
- Les deux panneaux changent de largeur avec la souris, ou avec les flèches du clavier quand leur bord a le focus. Un bouton dans la ligne du titre, de chaque côté, les masque et les affiche.
- Le diagramme garde toujours au moins 200 pixels. Si la fenêtre est trop étroite pour les deux panneaux, seul le dernier ouvert est affiché. Les largeurs choisies reviennent quand elle s’agrandit.
- Les largeurs et les panneaux masqués sont enregistrés avec le thème, dans les paramètres de l’utilisateur.
- Quand sa place change, un diagramme que l’utilisateur n’a pas déplacé est de nouveau ajusté. Sinon, le centre de la vue ne bouge pas.
- **À tester :** choisir une vue, une procédure et une fonction, copier une partie du texte, changer la largeur des panneaux, les masquer, puis fermer et rouvrir l’application.

### 14. Colorer le SQL
- Dans le panneau SQL, les mots-clés, les types et les fonctions, les textes, les commentaires, les nombres et les variables ont chacun leur couleur.
- La syntaxe est une contribution à part, distincte de l’analyse (voir [Modules](Modules.md)). Sans elle, le texte s’affiche sans couleur.
- Les couleurs suivent le thème. Elles restent lisibles sur le fond et sur la sélection (contraste d’au moins 4,5).
- Un mot dans un texte, un commentaire ou un nom entre délimiteurs n’est pas coloré comme un mot-clé. Un nom après un point non plus.
- **Limite :** l’éditeur reconnaît des mots, il ne lit pas la requête. Une colonne qui porte le nom d’un mot-clé ou d’un type, par exemple `Date`, est colorée si elle est écrite sans crochets ni point. Dans SQL Server, les noms fréquents comme `Level` ou `Type` ne sont donc pas traités comme des mots-clés.
- **À tester :** une vue, une procédure et une fonction, puis changer de thème.

### 15. Explorer une base PostgreSQL
- Un nouveau module lit PostgreSQL 14 ou plus récent, avec les mêmes onglets et les mêmes couleurs SQL (voir [Modules](Modules.md)).
- Les vues, les vues matérialisées et les fonctions écrites avec `BEGIN ATOMIC` donnent leur diagramme.
- **Limite :** PostgreSQL ne sait pas ce qu’utilise une fonction ou une procédure en PL/pgSQL. Elle est atténuée et sans diagramme, mais son SQL est lisible. **Used by** ne la montre donc pas pour ses tables.
- **À tester :** **New connection**, **PostgreSQL**, puis une table, une vue et une fonction. Sur un serveur sans certificat, choisir d’abord **Only if the server supports it** dans **Advanced**.

### 16. Alléger la barre d’action
- La page n’a plus qu’une barre, avec des icônes sans texte. L’infobulle et le nom d’accessibilité donnent le texte, même quand le bouton est désactivé.
- Les options d’affichage du diagramme sont dans un cadre à part. **Types** est la première. Une option active a un fond et un trait en dessous.
- La barre de titre et la barre des tâches donnent le nom de la base ouverte et son nombre total de tables, par exemple « Sales (310) ».
- Le nombre de tables du diagramme est en haut à droite du diagramme. Il laisse passer la souris.
- Pour ajouter une option : un `ToggleButton` avec le style `Button.ToolbarOption` dans `DisplayOptions`, et sa propriété dans `DiagramOptionsViewModel`.
- **À tester :** chaque icône et son infobulle, un long nom de base, une fenêtre étroite et les trois thèmes.

### 17. Masquer toutes les colonnes
- Dans les options d’affichage, un bouton ouvre la liste des colonnes à montrer : **All columns** ou **No columns**. Son icône montre le choix actuel. Les prochains choix sont dans [la liste à faire](../todo.txt).
- Avec **No columns**, chaque table est un rectangle avec son nom. Les tables sont replacées, et tous les liens restent, avec leur flèche.
- Chaque clé étrangère garde sa propre flèche, même entre deux mêmes tables. Une table avec beaucoup de clés étrangères est donc plus haute.
- **Types** est désactivé sans colonne, et retrouve son état avec les colonnes.
- **Save** enregistre le diagramme affiché, donc sans colonne.
- **À tester :** passer d’un choix à l’autre sur une table, une vue, une perspective et la base entière, dans les deux dispositions.

### 18. Montrer seulement les clés
- Le choix **Keys only** montre les colonnes de la clé primaire et des clés étrangères, dans l’ordre de la table.
- Une clé étrangère vers une table absente du diagramme reste montrée, sans lien. Sa marque **FK** est présente, comme avec toutes les colonnes.
- Un lien peut partir d’une colonne unique qui n’est pas une clé. Elle est montrée si ce lien est dessiné.
- Une table sans clé est un rectangle avec son nom. **Types** reste utilisable.
- **À tester :** les trois choix sur une table, une vue et une perspective.

### 19. Colonnes favorites
- Une étoile au bout de chaque colonne dit si elle est favorite : vide ou pleine. Un clic change ce choix et l’enregistre aussitôt, sans explorer la table. Les clés n’ont pas d’étoile, car elles sont toujours montrées.
- Un bouton à côté de **Types** montre ou masque les étoiles.
- Le choix **Keys and favorites** montre les clés et les favoris. Y retirer une étoile masque la colonne, et la table reste en place.
- Les favoris valent pour tous les diagrammes de la base. Ils sont dans la table `FavoriteColumns`, par noms de schéma, de table et de colonne, car **Analyze** recrée les colonnes. Le favori d’une colonne disparue est gardé sans message, et retrouvé si elle revient.
- En dessous de 30 % de zoom, les étoiles sont masquées, car elles sont trop petites pour être cliquées.
- Les étoiles ne peuvent pas être changées au clavier.
- **À tester :** choisir des favoris avec **All columns**, passer à **Keys and favorites**, retirer une étoile, relancer **Analyze**, puis enregistrer avec **Save**.

### 20. Colonnes favorites d’une perspective
- Un marque-page, à gauche de l’étoile, choisit les favoris de la perspective. Chaque marque a son bouton. Celui du marque-page est désactivé sans perspective, et son choix est gardé.
- Seules les tables de la liste de la perspective ont des marque-pages, même quand le diagramme montre d’autres tables.
- Le choix **Keys and all favorites** montre les clés, les favoris de la base et ceux de la perspective. Sans perspective, le diagramme montre **Keys and favorites**, et ce choix revient avec la prochaine perspective.
- Pendant une création ou une modification, les marque-pages font partie de la perspective : **Save** les enregistre, **Cancel** les oublie. Sinon, un clic est enregistré aussitôt.
- Ils sont dans la table `PerspectiveFavoriteColumns`, par noms. Une table retirée de la perspective garde ses favoris pour son retour.
- **À tester :** ouvrir une perspective, choisir des marque-pages, explorer une voisine, choisir **Keys and all favorites**, revenir à la base entière, puis modifier la perspective.

### 21. Montrer les colonnes utilisées
- Le choix **Keys and used columns** montre les clés et les colonnes que le SQL de la vue, de la procédure ou de la fonction utilise, même dans un calcul, une condition ou un tri. `SELECT *` les donne tous.
- Les colonnes sont suivies à travers les autres vues, procédures et fonctions. Toutes les colonnes utilisées par une vue comptent, même si une seule de ses colonnes est lue.
- Ce choix demande une vue, une procédure ou une fonction. Sinon, le diagramme montre **Keys only**, et ce choix revient avec la prochaine. Une table voisine ajoutée par un clic montre seulement ses clés.
- Une colonne utilisée ne doit jamais être masquée en silence. Une table dont la liste n’est pas complète montre donc toutes ses colonnes, et un message en bas du diagramme donne le nombre de ces tables.
- Une analyse faite avant cet incrément ne connaît pas les colonnes. Tout est montré, et le message invite à choisir **Analyze**.
- Limite : du SQL dynamique est un texte que le moteur ne lit pas, et rien ne le signale. Une colonne utilisée seulement là est masquée.
- Ce que chaque moteur sait est décrit dans [les modules](Modules.md).
- **À tester :** choisir **Analyze**, ouvrir une vue, une procédure et une fonction avec ce choix, explorer une voisine, revenir à une table, puis comparer avec le SQL affiché à droite.

### 22. Partager les réglages d’affichage entre plusieurs bases
- Les réglages d’affichage d’une base contiennent ses perspectives, ses colonnes favorites, la disposition, l’affichage des types, les marques et les colonnes montrées. Chaque base a les siens.
- La disposition, les types, les marques et les colonnes montrées sont enregistrés à chaque changement, dès que le diagramme est dessiné. Un choix qui ne peut pas être dessiné n’est donc pas gardé. Tant que rien n’est changé, la base suit `settings.json`. Le thème et la largeur des panneaux restent communs à toutes les bases.
- Ces choix valent pour toute la base, pas pour une perspective ou une exploration. Comme avant, **Keys and all favorites** et **Keys and used columns** sont remplacés à l’écran quand ils n’ont pas de sens, et reviennent ensuite.
- En bas de la fenêtre de connexion, **Display settings** propose **Its own** ou **Same as** une autre base du même type. La ligne est absente s’il n’y en a pas. Le choix s’applique seulement quand la fenêtre est validée. L’application ajoute cette ligne sous la page du module, qui ne la connaît pas.
- Seuls des réglages réellement utilisés sont proposés. Une base qui utilise ceux d’une autre n’apparaît donc pas : il suffit de choisir cette autre base.
- Dans la liste des bases, la ligne de détail se termine par **Display of** et le nom de l’autre base.
- Le partage n’est pas une copie : un changement depuis une base vaut pour toutes. La confirmation de suppression d’une perspective nomme les autres bases concernées.
- Une table ou une colonne absente d’une des bases reste enregistrée. En modification, la table porte la mention « missing ». Seul l’utilisateur la retire, et elle disparaît alors pour toutes les bases.
- Les réglages propres de la base sont mis de côté, sans changement, et reviennent avec **Its own**.
- Si la base est ouverte, sa page se met à jour. Une perspective non enregistrée demande d’abord une confirmation. En cas de refus, seule la connexion est enregistrée.
- Quand une base est retirée, ses réglages restent si une autre les utilise, avec la mention « removed ». Ils sont supprimés quand la dernière base les quitte, après une confirmation.
- **À tester :** lier une base de développement à celle de production avec le crayon, l’ouvrir, changer la disposition et un favori, ouvrir l’autre base, puis revenir à **Its own**.

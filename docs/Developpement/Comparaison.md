# Comparaison de deux bases

## Découpage

| Élément | Rôle |
|---|---|
| `IDatabaseComparisonService` | Lit les deux structures enregistrées et donne leurs différences. Aligne les lignes de deux textes |
| `StructureConverter` | Convertit les objets typés en une forme commune, `ComparableElement` |
| `StructureComparer` | Compare deux listes d’éléments communs. Ne connaît aucun type d’objet |
| `SqlTextNormalizer` | Ignore les espaces d’un texte SQL, avec la syntaxe donnée par le module |
| `LineComparer` | Aligne deux textes ligne par ligne |
| `ComparisonAdapter`, `ComparisonPage` | Choix des bases, filtres, recherche et affichage |

Le calcul est dans le domaine. Il ne contient ni SQL ni nom de moteur. Un nouveau type d’objet demande seulement une conversion.

Les objets propres à un moteur n’en demandent même pas. Le module donne leur sorte (`ISpecificKind`), avec un nom au singulier et un nom au pluriel pour le titre de la section, puis leurs propriétés. `IDifference.GroupName` contient ce titre : l’écran ne connaît donc aucune sorte.

Les détails propres à un moteur sur un objet commun (`ISpecificDetails.SpecificProperties`) s’ajoutent à ses propriétés. Une propriété absente d’un seul côté est une différence, sauf si l’analyse de ce côté n’a pas lu `SpecificProperties` : sa valeur est alors inconnue.

## Reconnaître un objet

1. Par son type, son schéma et son nom exact, dans la même table ou la même vue.
2. Sinon, par son contenu, si son nom a été choisi par la base dans au moins un des deux cas. SQL Server donne par exemple un nom différent dans chaque base.

Une table n’a qu’une clé primaire : son nom ne sert jamais à la reconnaître.

Une table créée par la base pour en compléter une autre, avec un nom choisi par la base (`ITable.CreatedFor`), est reconnue par la table qu’elle complète. Un index qui contient ce nom est reconnu par ses champs.

## Ne jamais conclure sans savoir

Chaque analyse enregistre ce qu’elle a pu lire (`IDatabaseStructure.Readings`).

- Partie non lue d’un côté : ses objets ne sont pas annoncés comme absents. Une seule ligne signale la partie.
- Partie lue partiellement : un objet absent est **Cannot be compared**.
- Sorte propre à un moteur : elle a sa propre lecture. Si une analyse ne connaît pas la sorte, elle est non lue, jamais absente.
- Valeur non lue : elle est affichée **Not read**.
- Analyse antérieure à cet enregistrement : les tables, les vues, les procédures et les fonctions sont considérées comme lues partiellement, le reste comme non lu.
- « No difference » n’est affiché que si tout a été lu des deux côtés.

## Comparer les textes

Le domaine n’accepte aucun package. `LineComparer` cherche donc lui-même la plus longue suite de lignes communes, une méthode classique. Les lignes identiques du début et de la fin sont retirées avant le calcul. Au-delà de 25 millions de cases, soit deux blocs de 5 000 lignes, la partie qui change est marquée d’un seul bloc.

## Navigation

La fenêtre a deux emplacements superposés : `PageHost` pour la page et `ToolHost` pour un outil. La page reste vivante derrière l’outil. Le diagramme et une perspective en cours de modification sont donc conservés, sans question. Ouvrir une autre base ferme l’outil, avec la question habituelle si une perspective est en cours.

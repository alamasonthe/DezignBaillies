# Proposition d’implémentation de l’interface WPF

La [maquette](../Utilisation/Interface.md) décrit le parcours envisagé. Ouvrir les réglages dans une page dédiée et la connexion dans un assistant avec test avant ouverture. Conserver les onglets pendant ces opérations.

## Passage à WPF


Conserver la fenêtre WPF .NET 10, les ressources dynamiques de Theming et l’injection existante. Utiliser Grid, GridSplitter, TreeView, TabControl et des DataTemplate. Prévoir des commandes clavier, un focus visible et des libellés accessibles. Aucun paquet supplémentaire pour cette première version.

| Responsabilité | Emplacement proposé |
| --- | --- |
| Catalogue, définition de vue, identifiants stables, contrat de génération et résultat | Domain/DezignBaillies.Contracts |
| Filtrage, ajout des voisines et calcul du graphe visible | Domain/DezignBaillies.Application |
| Sélection, onglets, disposition des panneaux et présentation native | Interface/DezignBaillies |
| Générateurs indépendants Mermaid et draw.io | Infrastructure, un projet par format |
| Enregistrement des générateurs disponibles | Bootstrap |

La vue référence les objets par identifiant de connexion, schéma, table et champ. La duplication copie les réglages et conserve la référence au catalogue. Après actualisation, signaler les éléments manquants et conserver les positions des autres tables.

Le service applicatif construit un graphe neutre de tables, champs et relations. Chaque générateur reçoit ce graphe et produit un document avec son format et son contenu. Les contrats restent indépendants de WPF. Bootstrap enregistre les implémentations selon les [règles CMP-002 et CMP-003](Architecture.md). La fenêtre consomme les contrats conformément à INT-001.

**Distinguer génération et interaction.** Un fichier Mermaid ou draw.io ne suffit pas pour cliquer sur un champ dans WPF. Pour la première version, un présentateur générique WPF affiche une scène de rectangles, textes et lignes associés aux identifiants du graphe. Un module de disposition séparé calcule cette scène. Les exporteurs utilisent le même graphe. La maquette HTML illustre le comportement et ne nécessite aucune intégration web dans WPF.

Si un moteur doit fournir son propre contrôle interactif, prévoir un contrat de présentation spécifique et une évolution explicite de la règle INT-001 et des tests associés. Les références directes à de nouveaux projets Interface sont actuellement interdites. Reporter ce choix jusqu’à la validation du besoin d’intégration.

## Première tranche à valider

Avec deux catalogues fictifs, ouvrir deux vues du même catalogue, en dupliquer une, masquer un champ, ajouter une table liée et comparer avec l’original. Vérifier ensuite que changer de base puis revenir conserve les deux configurations. Valider ce parcours avant d’investir dans les connecteurs et le placement automatique de grands schémas.

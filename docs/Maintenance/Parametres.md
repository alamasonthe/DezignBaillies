# Dépanner les paramètres de Désign’Baillies

## Localiser les fichiers

Dans la session Windows de la personne concernée, saisissez `%AppData%\DezignBaillies` dans la barre d’adresse de l’Explorateur de fichiers.

| Fichier | Rôle |
| --- | --- |
| `%AppData%\DezignBaillies\settings.json` | Préférences du compte Windows, notamment le thème et le chemin de la base. L’application crée le dossier si nécessaire lors de l’écriture. |
| `settings.json` à côté de l’exécutable | Valeurs par défaut, si ce fichier existe. Une préférence utilisateur est prioritaire pour la même clé. |

L’absence du fichier utilisateur avant la première sauvegarde est normale. Le paramètre `DatabasePath` contient le chemin de la base. Les données restent dans un fichier distinct.

Dans la section `DezignBaillies`, `FullDiagramTableLimit` donne le nombre de tables jusqu’auquel une base s’ouvre avec son diagramme complet. Au-delà, l’utilisateur choisit d’abord une table ou **Entire database**. `"0"` demande toujours ce choix. C’est un texte, donc entre guillemets. Une valeur absente ou invalide donne 50 tables.

Cinq autres valeurs de cette section donnent l’affichage à l’ouverture d’une base : `DiagramLayout`, `"Horizontal"` ou `"Vertical"`, `ShowTypes`, `ShowFavorites` (les étoiles des favoris) et `ShowPerspectiveFavorites` (les marque-pages des favoris d’une perspective), `"true"` ou `"false"`, et `ColumnDisplay`, `"All"`, `"Keys"`, `"KeysAndFavorites"`, `"KeysAndAllFavorites"`, `"KeysAndUsedColumns"` ou `"None"`, pour montrer toutes les colonnes, seulement les clés, les clés et les favoris, les mêmes avec les favoris de la perspective, les clés et les colonnes utilisées par une vue, une procédure ou une fonction, ou aucune colonne. La barre d’action les change ensuite sans modifier ces réglages. Une valeur absente ou invalide donne `"Horizontal"`, `"true"` et `"All"`.

Les réglages des diagrammes sont rangés par format, par exemple dans la section `drawio`. Leurs valeurs sont décrites dans [Modules](../Developpement/Modules.md#réglages-des-diagrammes).

## La page d’accueil affiche « Databases unavailable »

La raison est affichée sous ce titre et écrite dans le journal. Corrigez-la ou choisissez un autre emplacement dans **Settings**. L’application réessaie à la fermeture de cette fenêtre.

- **« created by a newer version »** : installez la version la plus récente de l’application.
- **« not a database of this application »** : le fichier appartient à un autre logiciel. Choisissez un autre emplacement.
- **« locked by another update »** : fermez toutes les instances de l’application, puis relancez-la. Si le message revient, une mise à jour a été interrompue. Gardez une copie du fichier, puis supprimez la ligne de la table `__EFMigrationsLock` avec un outil SQLite. L’application ne le fait jamais elle-même.

## Revenir à la base d’avant une mise à jour

Avant de mettre à jour une base existante, l’application en crée une copie à côté du fichier, par exemple `DezignBaillies.db.20261227-214500.bak`. Pour la reprendre, fermez l’application, mettez de côté le fichier actuel, puis donnez son nom à la copie. Utilisez ensuite la version précédente de l’application, sinon la mise à jour sera refaite.

L’application ne supprime pas ces copies. Celles faites avant le chiffrement des textes SQL les contiennent en clair. Supprimez-les vous-même si elles ne servent plus.

## Les textes SQL ne peuvent pas être lus

La base de l’application a été copiée depuis un autre compte Windows ou un autre ordinateur. Seul le compte qui a fait l’analyse peut lire les connexions et les textes SQL. Saisissez de nouveau la connexion, puis choisissez **Analyze**. Les tables, les diagrammes et les perspectives restent utilisables en attendant.

## Les paramètres ne se chargent pas

Si le message « The settings could not be loaded. » apparaît, vérifiez que le compte peut lire chaque fichier présent et que son contenu est du JSON valide.

Pour isoler un problème lié au profil, fermez l’application et renommez le fichier utilisateur en `settings.json.bak` après avoir vérifié que ce nom est libre. Relancez l’application et ouvrez **Settings**. Si le problème disparaît, recréez les préférences depuis [les réglages](../Utilisation/index.md). Pour revenir à l’état initial, fermez l’application, mettez de côté tout nouveau fichier créé et redonnez à la sauvegarde son nom d’origine.

## Les modifications ne sont pas toutes enregistrées

Les réglages sont enregistrés un par un. En cas d’erreur, les premières modifications peuvent déjà être conservées. Vérifiez que le compte peut créer le dossier et écrire dans le fichier utilisateur. Rouvrez **Settings**, contrôlez **Database location** et **Theme**, puis enregistrez les modifications manquantes avec **Save**. Relancez l’application pour confirmer leur conservation.

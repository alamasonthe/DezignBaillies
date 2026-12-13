# Dépanner les paramètres de Désign’Baillies

## Localiser les fichiers

Dans la session Windows de la personne concernée, saisissez `%AppData%\DezignBaillies` dans la barre d’adresse de l’Explorateur de fichiers.

| Fichier | Rôle |
| --- | --- |
| `%AppData%\DezignBaillies\settings.json` | Préférences du compte Windows, notamment le thème et le chemin de la base. L’application crée le dossier si nécessaire lors de l’écriture. |
| `settings.json` à côté de l’exécutable | Valeurs par défaut, si ce fichier existe. Une préférence utilisateur est prioritaire pour la même clé. |

L’absence du fichier utilisateur avant la première sauvegarde est normale. Le paramètre `DatabasePath` contient le chemin de la base. Les données restent dans un fichier distinct.

## Les paramètres ne se chargent pas

Si le message « The settings could not be loaded. » apparaît, vérifiez que le compte peut lire chaque fichier présent et que son contenu est du JSON valide.

Pour isoler un problème lié au profil, fermez l’application et renommez le fichier utilisateur en `settings.json.bak` après avoir vérifié que ce nom est libre. Relancez l’application et ouvrez **Settings**. Si le problème disparaît, recréez les préférences depuis [les réglages](../Utilisation/index.md). Pour revenir à l’état initial, fermez l’application, mettez de côté tout nouveau fichier créé et redonnez à la sauvegarde son nom d’origine.

## Les modifications ne sont pas toutes enregistrées

Les réglages sont enregistrés un par un. En cas d’erreur, les premières modifications peuvent déjà être conservées. Vérifiez que le compte peut créer le dossier et écrire dans le fichier utilisateur. Rouvrez **Settings**, contrôlez **Database location** et **Theme**, puis enregistrez les modifications manquantes avec **Save**. Relancez l’application pour confirmer leur conservation.

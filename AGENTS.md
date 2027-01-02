# Consignes du projet Désign'Baillies

Sauf indication contraire de l’utilisateur, les éléments créés dans le projet doivent être modifiables.

- Déclarer toutes les propriétés avec un getter et un setter accessibles au même niveau que la propriété. En C#, utiliser `get; set;` dans les contrats et les propriétés automatiques.
- Exposer des collections modifiables. Utiliser `IList<T>` lorsque le contrat expose une liste ordonnée.
- Éviter les déclarations et mécanismes qui imposent la lecture seule, notamment `readonly`, `const` et les accesseurs `init`.

## Packages NuGet

Lors de chaque installation d’un package NuGet, vérifier les versions disponibles sur la source NuGet et installer par défaut la dernière version stable compatible avec le projet.

## Langue de l’application

Tous les textes de l’application, y compris les libellés d’accessibilité, les messages et les messages d’erreur, doivent être rédigés strictement en anglais. Tous les identifiants du code, notamment les noms de variables, de classes et d’objets, doivent également être strictement en anglais.

## Vocabulaire

- Le mot standard des bases de données prévaut sur toute préférence, par exemple `Column` et non `Field`.
- Ce qui n’existe que dans un seul produit, par exemple PostgreSQL, reste dans son module. Le domaine ne le connaît pas.
- Ce qui est standard, par exemple `IsNullable`, est une propriété typée du domaine, pas un texte.
- Le glossaire est dans `docs/Vocabulaire`.
- Avant de nommer une notion, lire `docs/Vocabulaire/index.md` : il donne les termes, leurs normes et les suffixes.

## Architecture

Les règles d’architecture sont les règles numérotées de `docs/Developpement/Architecture.md` et les tests de `test/Architecture`, avec leurs listes d’exceptions et de packages autorisés.

- **Interdiction d’ajouter, de modifier, d’assouplir, de contourner, de désactiver ou de supprimer une règle d’architecture sans l’accord explicite de l’utilisateur, donné pour ce changement précis.** Les listes d’exceptions, de dossiers, de types et de packages sont comprises. Un « go » sur une fonction n’est pas cet accord.
- Quand une règle gêne : s’arrêter, montrer la règle, le code qui la viole et les solutions qui la respectent. Ne pas adapter la règle au code. Une exception se demande seule, avant d’écrire le code.
- Respecter l’intention d’une règle, pas seulement son test. Un test qui passe ne prouve pas que l’architecture est respectée. Contourner une règle est pareil que la violer.
- Signaler aussitôt une règle qui laisse passer une erreur, et proposer un test plus strict.
- Modifier `test/Architecture` seulement avec l’outil d’édition, jamais avec une commande : `.claude/settings.json` fait alors demander l’autorisation à l’utilisateur.
- Dans chaque compte rendu, citer tout changement fait dans `test/Architecture`, même minime, ou écrire qu’il n’y en a pas. Pour chacun, montrer la règle avant et après, ce qui était refusé et ce qui est accepté maintenant.

### Styles

Les styles de `Theming/Styles` sont un standard à suivre. Leur liste est fermée (INT-014).

- Une page nouvelle ou modifiée utilise les styles **existants**. Deux éléments qui ont le même rôle ont le même style, sur tous les écrans.
- **À la question de créer un style, la réponse est NON.** Plus il y a de styles, moins la cohérence est gérable.
- S’il semble en manquer un : s’arrêter avant d’écrire le code. Montrer le style existant le plus proche, dire pourquoi il ne convient pas, puis les avantages et les inconvénients d’un nouveau style.
- Seul un oui explicite de François, pour ce style nommé, permet de le créer. Un « go » sur une page, une fonction ou un plan n’est pas cet accord.
- Ne pas détourner un style existant : changer son rôle ou son apparence pour un seul écran revient à en créer un. Renommer un style ou changer sa base demande le même accord.
- Ne pas définir une apparence ailleurs : page, module, `App.xaml` ou C#.
- Modifier `Theming/Styles` et `.claude` seulement avec l’outil d’édition, jamais avec une commande. L’autorisation est alors demandée à l’utilisateur.

### Domaine

- Un objet du domaine contient des faits. Il ne sait pas qui le reçoit.
- Le domaine (`Contracts` et `Application`) ne connaît aucune interface graphique.
- Le domaine peut transporter un payload dont il ignore le contenu : un `object` rendu par un module pour l’interface, un `string` de réglages. Il ne le lit pas, ne le convertit pas et ne nomme aucune techno. C’est un choix d’architecture accepté.
- L’interface a ses adaptateurs et ses DTO pour l’affichage. L’infrastructure a les siens pour chaque sortie.
- Ne pas modifier un écran pour les besoins d’un export.
- Le démarrage appartient à Bootstrap : recherche des DLL, services, ordre de démarrage, valeurs par défaut. Un code qu’une autre interface, par exemple Blazor, devrait recopier n’a pas sa place dans l’interface WPF.
- Un texte destiné à l’utilisateur n’est jamais relu par le code pour décider quelque chose.

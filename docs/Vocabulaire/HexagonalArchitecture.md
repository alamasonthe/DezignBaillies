# Hexagonal architecture

La solution sépare le métier des techniques qui l’entourent. Le domaine ne dépend d’aucune autre partie. L’interface et l’infrastructure passent par ses ports.

## Parties

| Terme | Définition | Dans la solution | Source |
| --- | --- | --- | --- |
| Domain | Le sujet auquel s’applique l’application, avec ses règles et ses cas d’usage. Il ne connaît ni l’interface graphique, ni les fichiers, ni les bases de données. | `Contracts` et `Application` | Eric Evans, [DDD Reference](https://domainlanguage.com/wp-content/uploads/2016/05/DDD_Reference_2015-03.pdf) |
| Port | Point d’échange entre l’application et un acteur extérieur, créé pour une seule intention. | Interfaces de `Contracts` | Alistair Cockburn, [Hexagonal architecture](https://alistair.cockburn.us/hexagonal-architecture) et [glossaire](https://gist.github.com/zkdiff/794f9d44b86ee49b2f0e4ce766a6981d) |
| Adapter | Code qui accorde le port de l’application avec un acteur extérieur. | Projets d’`Interface` et d’`Infrastructure`, et modules | Alistair Cockburn, [Hexagonal architecture](https://alistair.cockburn.us/hexagonal-architecture) et [glossaire](https://gist.github.com/zkdiff/794f9d44b86ee49b2f0e4ce766a6981d) |
| Entity | Objet du métier défini par son identité, et non par ses attributs. | `Contracts` et `Application` | Eric Evans, [DDD Reference](https://domainlanguage.com/wp-content/uploads/2016/05/DDD_Reference_2015-03.pdf) |

`Bootstrap` relie ces parties au démarrage : il enregistre les services et charge les modules.

## Suffixes

Un suffixe donne le rôle d’une classe. Il suit un terme métier, par exemple `CatalogService` ou `DocumentationAdapter`. Le contrat d’une classe porte le même nom, précédé de `I`.

| Suffixe | Définition | Où on le trouve | Source |
| --- | --- | --- | --- |
| `Service` | Opération importante du métier qui n’appartient naturellement ni à une entité ni à un autre objet du métier. Dans l’interface, c’est une opération que plusieurs écrans partagent. | `Contracts` et `Application` ; dossier `Services` de l’interface ; `Infrastructure`, quand elle réalise le contrat | Eric Evans, [DDD Reference](https://domainlanguage.com/wp-content/uploads/2016/05/DDD_Reference_2015-03.pdf) |
| `Factory` | Crée des objets complexes à la place du code qui en a besoin. | `Contracts` et `Application` ; `ViewModels` de l’interface ; `Infrastructure` | Eric Evans, [DDD Reference](https://domainlanguage.com/wp-content/uploads/2016/05/DDD_Reference_2015-03.pdf) |
| `Repository` | Donne accès aux objets du domaine qui sont conservés, sans dire où ni avec quelle technologie. | Contrats dans `Contracts` ; une réalisation par technologie dans `Infrastructure` | Eric Evans, [DDD Reference](https://domainlanguage.com/wp-content/uploads/2016/05/DDD_Reference_2015-03.pdf), Repositories |
| `Orchestrator` | Dirige d’autres éléments, sans faire leur travail. | `Bootstrap` | ISO/IEC 18384-1:2016, [2.16, orchestration](https://cdn.standards.iteh.ai/samples/63104/4caa514dd15d45bd81377141058150fe/ISO-IEC-18384-1-2016.pdf) |
| `Adapter` | Convertit les objets du domaine en DTO ou en lignes de liste, ou l’inverse. C’est une classe de l’adaptateur au sens de l’architecture. | Dossier `Adapters` de l’interface ; `Infrastructure` | Alistair Cockburn, [Hexagonal architecture](https://alistair.cockburn.us/hexagonal-architecture) et [glossaire](https://gist.github.com/zkdiff/794f9d44b86ee49b2f0e4ce766a6981d) |
| `Dto` | Objet qui transporte des données, sans règle métier. L’auteur le décrit entre deux processus. Ici, il transporte les données entre le domaine et un affichage, un fichier ou la base de l’application. | Dossier `Dtos` de l’interface ; `Infrastructure` | Martin Fowler, [Data Transfer Object](https://martinfowler.com/eaaCatalog/dataTransferObject.html) |
| `ViewModel` | État et actions d’un écran ou d’une ligne de liste. Il ne connaît pas la vue. | Dossier `ViewModels` de l’interface | Microsoft, [Model-View-ViewModel](https://learn.microsoft.com/en-us/dotnet/architecture/maui/mvvm) |

[Retour au vocabulaire](index.md)

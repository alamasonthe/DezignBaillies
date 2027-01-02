# Vocabulaire de Dézign’Baillies

Ce vocabulaire fixe les mots de la solution. Un mot désigne une seule notion, et une notion n’a qu’un mot, dans le code, à l’écran et dans la documentation.

Un nom se compose d’un terme métier, suivi si besoin d’un suffixe qui donne le rôle de la classe. Par exemple, `CatalogService` est le service du catalog.

Un nom dit le concept exact. Les mots génériques, comme Result, Kind, Data ou Info, ne disent pas ce qu’est la chose et ne sont pas utilisés.

## Catégories

- **Domaine**
  - [Database](Domaine/Database.md) : la base de données relationnelle et ce qu’elle contient.
  - [Modules](Domaine/Modules.md) : les modules qui complètent l’application.
  - [Tooling](Domaine/Tooling.md) : les outils qui aident l’utilisateur à parcourir et à découvrir une base.
- [Transverse](Transverse.md) : ce qui sert à toute la solution.
- [Hexagonal architecture](HexagonalArchitecture.md) : les parties de la solution et les suffixes des classes.

## Normes

Les termes de la catégorie Database viennent de deux normes :

- **ISO/IEC 9075:2023, Database language SQL.** Elle nomme les objets d’une base de données relationnelle. La [partie 1, Framework](https://www.iso.org/standard/76583.html), donne les notions communes. La [partie 11, Information and definition schemas](https://www.iso.org/standard/76586.html), définit les vues qui décrivent une base. Ces vues sont présentées dans [Information schema](References/InformationSchema.md).
- **ISO/IEC 2382, Information technology, Vocabulary.** Sa partie 17, Databases, définit les notions générales : base de données, schéma, système de gestion de base de données. Un [aperçu de l’édition 1996](<https://cdn.standards.iteh.ai/samples/7260/02974319fbf341e595dcc322d91ad853/ISO-IEC-2382-17-1996.pdf>) est public.

Une notion absente de ces normes, par exemple l’index, prend le terme d’un moteur de base de données. La source nomme alors ce moteur.

La construction des noms suit une troisième norme :

- **ISO/IEC 11179-5:2015, Naming principles.** Elle demande à une convention de nommage d’écrire ses règles, notamment sémantiques, syntaxiques et lexicales. La règle sémantique de la solution est la suivante : chaque partie d’un nom est un terme défini dans ce vocabulaire.

Les règles lexicales de la solution fixent l’écriture d’un nom :

- Un type, une propriété, une méthode ou un événement commence par une majuscule : `DatabaseStructure`.
- Un paramètre ou une variable commence par une minuscule : `tableId`.
- Un champ privé commence par un souligné, puis une minuscule : `_settings`.
- Une interface commence par `I`, et un type générique par `T`.
- Une énumération se termine par `Enum`.
- Une méthode asynchrone que l’on peut attendre se termine par `Async`.

### Une notion, un mot

Les deux normes emploient parfois un même mot pour deux notions. La solution donne un mot à chaque notion.

| Notion | Dans la solution | ISO/IEC 2382 | ISO/IEC 9075 |
| --- | --- | --- | --- |
| La base de données | `Database` | database | catalog |
| La description complète d’une base | `Structure` | schema, décrit comme la description de la « structure of a database » | |
| Le texte qui précède le nom d’un objet, par exemple `dbo` ou `public` | `SchemaName` | | schema name |
| L’ensemble des contributions des modules | `Catalog` | | |

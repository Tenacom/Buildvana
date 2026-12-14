# Documentation inventory

This file is specific to this repository. Rewrite it when `.claude` is copied to another repository. `rules/common/documentation.md` holds the rules. This file lists what they apply to here: the files, the subfolders of `docs/`, the shared outlines, the generated regions, and the published documentation.

## Files

The following are documentation:

- `README.md`
- `CHANGELOG.md`
- `docs/`, which the documentation site renders
- `graphics/README.md`
- `src/<project>/NuGet-README.md`

The following are not documentation:

- `THIRD-PARTY-NOTICES.md` holds the copyright notices of code dependencies;
- `THIRD-PARTY-GRAPHICS.md` holds the copyright notices of the graphic elements in `graphics/`.

## Subfolders of `docs/`

The pages about Buildvana as a whole sit in `docs/` itself: the home page, the getting-started page, and the pages about the layout and the configuration of a repository. Every other page sits in one of these folders. The title of each folder is in its `_folder.yml`.

- `04-sdk/`, titled "Buildvana SDK": the pages about Buildvana SDK.
- `04-sdk/05-modules/`, titled "Modules": the modules folder, with one page per Buildvana SDK module.
- `05-bv/`, titled "bv": the pages about `bv`, the hooks included.
- `05-bv/05-commands/`, titled "Commands": the commands folder, with one page or one folder per `bv` command or command group.
- `05-bv/05-commands/dependencies/`, titled "Dependency management": the folder of `bv dependencies`, with its concept page, its guides, and its command page.

The folder of a command holds the documentation of one command or command group, when that documentation takes several pages. "Command pages" below says which of its pages is the command page.

A number prefix orders the entries of a folder that a reader reads in order, as "Order in the navigation" in `doc-layouts/site.md` says. The order is the one of a first reading. `docs/` itself, `04-sdk/`, `05-bv/`, and the folder of a command have prefixes. The entries of the modules folder and of the commands folder sort by name, and have no prefix.

## Shared outlines

"Shared outlines" in `skills/docs/pages.md` defines the shared outline. The repository has the ones below.

### Module pages

A module page documents one Buildvana SDK module, in the modules folder. Its title is the name of the module.

Its level 2 headings come in this order, each present when the module has the content:

- "Configuration", for the properties and the `buildvana.jsonc` settings that the user sets;
- "Usage", for items, tasks, and targets;
- "Diagnostics", for a link to the range of the module in the diagnostics page of Buildvana SDK.

A migration section comes last, when the page has one.

### Command pages

A command page documents one `bv` command or command group. It is a reference, and it sits in the commands folder, or in the folder of its command.

In the folder of a command, the command page is the one page of the type `reference`. The other pages of that folder do not follow this outline.

The summary paragraph comes first, then the usage line of each command that the page documents. "Options" and "Exit codes" follow, in that order, and the topic sections come last.

A reader often comes for one option, or for one exit code. The topic sections can also name an option as a thing the reader has met.

A row of either table says what its item means in one sentence, and links the topic section that explains it, if necessary.

Every command page has an "Options" section, because a reader searches a page for that word. When a command has no option of its own, the section says so, and names the global options: "This command has no options of its own. The global options still apply."

## Generated regions

| Region             | Page            | Owner                                  |
| ------------------ | --------------- | -------------------------------------- |
| `TOOLCHAIN-FLOORS` | `docs/index.md` | `.buildvana/hooks/deps/post-update.cs` |

## Published documentation

The repository has a documentation site on GitHub Pages, with an API reference of `Buildvana.Runtime` alone. The layout file of the repository is `.claude/doc-layouts/site.md`, which describes the site.

- The stable part is at `https://tenacom.github.io/Buildvana/`, and the preview part at `https://tenacom.github.io/Buildvana/preview/`. `Documentation.SiteUrl` in `tools/ProjectFacts.cs` holds the first URL.
- `Buildvana.Runtime` is the one package that `docgen.json` names, because it is the one library that the code of a repository references, in a hook. `bv` is a tool, and Buildvana SDK has no API that a project calls.
- `docs/index.md` is the home page, and the introduction to Buildvana. Its title is `title` in its front matter, and `site.homeTitle` in `docgen.json` names its entry in the navigation "Introduction".
- The title of every page is `title` in its front matter, and no page has a level 1 heading. The generator has one title per page, for the navigation, the heading, and the URL, so a title is short and leaves out what its folder says: "Wine", not "Wine module".
- Under the URL of a part, a page of `docs/` itself is `<title>.html`, with the title as the generator slugifies it, such as `getting-started.html`. A page of a folder follows the slugified titles of its folders, as in `buildvana-sdk/modules/wine.html`.
- The header of a transitive override file that `bv` writes links a page of the site by its URL. A change to the title of the page about `bv dependencies`, or of a folder above it, changes that URL. Keep the URL with `slug`, or change the link in the same commit.
- The page of a type is `api/<namespace>.<type>.html`, such as `api/Buildvana.Runtime.BuildvanaConfig.html`. The page of a namespace is `api/namespaces/<namespace>.html`. The page of a package is `api/packages/<package id>.html`, with the package id in lowercase.
- `dotnet run tools/docs.cs` builds the site into `.buildvana-temp/docs-site`, from the home directory. With `-- serve`, it also serves the site on `http://localhost:8080/Buildvana/`, and builds it again on every change. The path of that URL is `site.basePath` in `docgen.json`. Without the packages of `bv pack`, it builds the pages alone.
- A documentation session checks the pages with `dotnet run tools/docs.cs -- --verbosity minimal`, as "Outside the gate" in `doc-layouts/site.md` says. The tool passes the option to the generator.
- Without the packages of `bv pack`, that build always reports DG5015, for the `<PackageList />` of the home page. It also reports each `cref:` link as a warning, because it cannot resolve one. Run `dotnet bv pack` first when a page that the session changed holds a `cref:` link.
- The workflow `docs.yml` builds both parts and deploys the site. The `docs` job of `release.yml` calls it after `bv release`.
- The run of `ci.yml` that packs also runs the generator on the packages it built, with every warning as an error. A defect of an XML comment of `Buildvana.Runtime`, or of a page under `docs/`, therefore fails the checks of a pull request.

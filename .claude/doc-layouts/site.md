# Layout of a repository with a documentation site

This file is the same in every repository that copies `.claude`. A fact specific to one repository lives in a rule file.

This file is a layout file, as "Layout files" in `rules/common/documentation.md` defines it. It holds the rules for a repository whose home directory holds `docgen.json`.

The rules of `rules/common/documentation.md` and of `skills/docs/pages.md` hold too, and this file adds to them. Do not read `no-site.md` with this file, because its rules contradict the ones below.

## The site

Meziantou.DocumentationGenerator builds the site. This file calls it the generator.

The generator builds two kinds of page:

- It renders every Markdown file under `docs/` as a page.
- It builds the API reference, when the repository has one. "API reference" below describes it.

`docgen.json` configures the generator. It holds what every build of the site shares, such as the site title and the packages of the API reference.

### Where the site is

- A public repository on `github.com` has its site on GitHub Pages, at `https://<owner>.github.io/<repo>/`.
- The site of a private repository has no host yet. Ask the maintainer before you add `docgen.json` to a private repository.

`rules/project/documentation-inventory.md` names the URL of the site.

### The two parts of the site

The site has two parts, and each part describes one release.

- The stable part describes the stable release with the highest version.
- The preview part describes the release with the highest version, stable or prerelease.

The preview part is the `preview` folder of the stable part. Its URL is therefore the URL of the site, followed by `preview/`.

Each part takes `docgen.json` and the pages from the tag of its release. Two facts follow:

- A change to a page reaches a part with the next release that the part describes.
- The page of a type that no release holds yet does not exist. It arrives with the release that adds the type.

### How the site is published

The workflow `docs.yml` builds both parts, and deploys the site.

For each part, the workflow reads the packages that `docgen.json` names from the assets of the release. No branch holds a generated page.

The workflow runs in two cases:

- The `docs` job of the release workflow calls it after `bv release`.
- A maintainer runs it by hand, to publish again.

## API reference

The API reference is the part of the site that documents the public API of a package. The generator builds it from the XML comments of the package, so the repository holds none of its pages.

A repository has an API reference when the `packages` property of `docgen.json` names a package. The property may be empty or absent. The site then holds the pages under `docs/` alone.

An entry of `packages` has three properties:

- `id` is the id of the package.
- `version` is `*-*`, which selects the highest version in a folder, prereleases included.
- `path` is `artifacts/Release`, the folder where `bv pack` leaves the packages.

A package that `packages` does not name gets no page.

Nothing edits a page of the API reference by hand. A fix goes in the XML comment that the page comes from.

`xml-comments.md` governs the text of a page. `skills/docs/pages.md` does not apply, and neither do the sentence rules.

### The pages of the API reference

The API reference has a page for each type, each namespace, and each package.

The path of a page follows the URL of a part of the site:

- The page of a type is `api/<namespace>.<type>.html`.
- The page of a generic type has the number of its type parameters after a hyphen, as in `api/<namespace>.<type>-2.html`.
- The page of a namespace is `api/namespaces/<namespace>.html`.
- The page of a package is `api/packages/<package id>.html`, with the package id in lowercase.

A package may have several target frameworks. A type still has one page, and a member present on only some target frameworks shows them there.

A namespace has one page too, even when several packages declare types in it. The page lists the types of every package, with the package of each.

## Structure of `docs/`

`docs/` is the content root of the site. Two rules follow from that, and `lint-docs.cs` checks both:

- The `content` section of `docgen.json` names `docs` as its `root`.
- `docs/index.md` exists, and `docs/README.md` does not.

### The home page

`docs/index.md` is the home page of the site.

The home page says what the product is, as the root README does. Where the site has an API reference, the `<PackageList />` component of the generator lists the packages there.

The repository has no `docs/README.md`, because the site has a navigation and needs no index.

### Folders

A subfolder that holds pages has a file named `_folder.yml`. The file describes the folder to the generator, and to a session.

- `title` is the name of the folder in the navigation.
- `description` says what the folder holds. It is not a list of the pages. The site shows it nowhere, so its reader is a session, or a person who reads the repository.
- `slug`, when present, is the path of the folder in the site. Without it, the generator takes the path from the title.
- The file may hold three keys of the contract, as "Keys from a folder" in `skills/docs/pages.md` says.

No folder takes the path `preview` in the site, because the preview part is there.

A folder and a page next to it may have the same title. The generator then builds the page as `<title>.html`, and the pages of the folder under `<title>/`.

`lint-docs.cs` checks that a subfolder with pages has a `_folder.yml` with a `title`, and that no folder takes the path `preview`.

### Order in the navigation

The generator sorts the entries of a folder by name. A number prefix of two digits, such as `01-`, therefore sets the position of a page or of a folder.

- The numbers of a folder start at `01`, and have no gap.
- A folder whose pages sort by name alone has no prefix on its pages. A folder of reference pages is an example.
- `sortOrder` is not used. The order of the files in a directory listing is then the order of the navigation.

The prefix reaches no URL, because the generator takes the URL of a page and of a folder from its title. The prefix is not part of the name that "File names" in `skills/docs/pages.md` governs.

No tool checks these rules.

### Moving a file

A file that moves, or gets another number, changes its path. The same change updates every link to the file.

The links to a file are in four places:

- the pages under `docs/`;
- "Unreleased changes" in the changelog;
- the rule files;
- the code.

`lint-docs.cs` and the generator find a broken link in a page and in the changelog. No tool finds one in a rule file or in the code.

## Pages

### Title and URL

The title of a page is `title` in its front matter, or a level 1 heading on the first line. The summary paragraph follows the title, when the page has one.

The generator takes the URL of a page from its title, and not from its file name. When the title of a published page changes, `slug` in the front matter keeps the URL.

### What a page leaves to the site

A page has no table of contents, and no ruler before a heading. The site lists the headings of a page by itself.

A chapter of a multi-page document has no navigation line either. The navigation of the site lists the chapters in order, by their number prefix.

One ruler remains: the ruler above a closing paragraph, which "The parts of a page" in `skills/docs/pages.md` describes.

`lint-docs.cs` checks that a page has no table of contents.

### What the generator does with a page

- It writes `description` of the front matter into the metadata of the published page.
- It shows `title` and `description` as plain text, and renders no Markdown in them. A backtick, an emphasis marker, and a link appear as typed.
- It ignores a property of the front matter that it does not know, such as `x-type`.
- It leaves out of the published page an HTML comment that sits on lines of its own.
- It renders a component of its own, such as `<PackageList />`. `.markdownlint-cli2.jsonc` admits the components under MD033.

A title and a description therefore hold no Markdown: no code span, no emphasis, and no link. Write the name of a command or of a file in them as plain words.

The rule holds for `title` and `description` of a `_folder.yml` too, because the navigation shows the title of a folder the same way. No tool checks it.

### Links

The form of a link in a page depends on its target:

- Link another page with a relative path to its Markdown file.
- Link a type, a member, or a namespace of the API reference with a `cref:` link, such as `[the parser](cref:T:<namespace>.<type>)`.
- Link a repository file outside `docs/` with a full URL, because the site publishes nothing outside its content root.

The generator gives a heading the anchor of GitHub's rules, on every Git host. `lint-docs.cs` checks an anchor of a page in that form.

A file that the Git host renders may link a page of the API reference that the next release adds. This is the one link to a page that does not exist yet.

## Planned pages and planned folders

"Planned pages" in `skills/docs/pages.md` defines the planned page.

The site publishes a planned page as it is. Do not keep it out of the site with `content.exclude` in `docgen.json`.

A folder can be planned too. A planned folder is a folder that holds a `_folder.yml` and no page.

The generator shows no folder without a page. A planned folder therefore reaches the navigation with its first page.

## The generator as a check

The generator runs as a phase of `inspect.cs --gate`. It reads the packages the gate built, and the gate reports each of its warnings as an error.

`inspect.cs --docs` runs the generator the same way, without a build. It reads the packages that the last `bv pack` left.

A warning of the generator is a defect of one of two things:

- an XML comment, such as a `cref` that names no member;
- a page under `docs/`, such as a link to a page or to a symbol that does not exist.

`rules/project/documentation-inventory.md` says where CI runs the generator.

### Outside the gate

A documentation session runs no gate, so it runs the generator by itself, before each commit. `rules/project/documentation-inventory.md` gives the command.

Run the generator with `--verbosity minimal`. It then prints one line per diagnostic, and one summary line with the number of errors and of warnings.

The other values of the option do not suit a session:

- With `quiet`, the generator prints the summary line alone. The session then reads a number of warnings, and not one of them.
- With `normal`, the default, it also prints its progress, on dozens of lines that a session has no use for.

Fix every diagnostic before the commit, as after a gate.

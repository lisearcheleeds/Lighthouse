# Install check

Installs the packages into empty projects and checks that everything compiles.
Then follows [the setup guide](../../Docs/en/setup.md) step by step in a new project, and plays the result.
Run it before a release and after changes to dependencies, assembly definitions, settings, templates or the setup guide.
The tests in `Client` cannot find these mistakes, because that project has every package and every dependency.

## Usage

```sh
Tools/InstallCheck/install-check.sh                 # all variants
Tools/InstallCheck/install-check.sh core animation  # only these
Tools/InstallCheck/install-check.sh guide           # after a change to the setup guide
```

It runs on macOS and in Git Bash on Windows. Unity must be installed and activated. The dependencies are downloaded from OpenUPM and Unity.
A variant takes a few minutes, most of it to unpack and import the render pipeline.

| Variable | Meaning | Default |
|---|---|---|
| `UNITY` | Unity executable | The version used by `Client`, installed with Unity Hub |
| `WORK_DIR` | Folder for the projects and logs. Keep the path short on Windows (260 characters limit) | A new temporary folder |
| `JOBS` | Number of variants to check at the same time | 2 |
| `TEMPLATE` | Archive of the Universal 3D template, which the guide starts from | The one of the Unity installation |
| `UNITYPACKAGE` | `LighthouseAll.unitypackage` that the variant `assets` imports, see [Release](../Release/README.md) | None, the folders are copied |

The exit code is 0 when every variant passed. The projects are kept, so that a failure can be opened in the editor.

## Variants

| Name | Packages |
|---|---|
| `core` | Lighthouse |
| `dialog` | Lighthouse, UIComponent and ScreenStack, without R3 |
| `addressable` | Addressable alone |
| `animation` | Animation alone |
| `inputlayer` | InputLayer alone |
| `texttable` | Language and TextTable, without TextMeshPro and Lighthouse |
| `all` | Every package |
| `assets` | Every package, copied into `Assets` like a `.unitypackage` |
| `guide` | Every package, set up with the whole guide |
| `guide-core` | Lighthouse and UIComponent, set up with the guide without its optional parts |
| `guide-dialog` | Lighthouse, UIComponent and ScreenStack, set up with the guide. Dialogs work without Addressable |

## What is checked

- Only the packages of the variant are in `manifest.json`, not even the built-in modules of Unity.
  A dependency that `package.json` does not declare is an error here.
  R3 itself (`org.nuget.r3`) is the exception: `com.cysharp.r3` does not declare it.
- The packages are installed as archives. They are read-only like an installed release, and nothing may be written to `Packages`.
- With Lighthouse installed: settings, scene ids, and a scene or dialog for every base class that the generator windows offer,
  with the default templates. One dialog has a template of the project, which contains a `LifetimeScope`.
- The result compiles in the editor and for a player.

## How the guide is checked

The `guide` variants start from the Universal 3D template, like a reader of the guide. One Unity process works through all sections:

- **Code** is taken from the Markdown files. A code block belongs to the file that its first line names.
  Whatever the guide marks as part of a package that is not installed is left out, as the guide tells its reader.
- **Menus, fields and values** are used by the names in the guide: a menu item is executed by its path, and a field is set by its label in the Inspector.
  No window opens: of a menu that opens one, only the existence is checked, and the code behind it is called.
  `GuideStages.cs` looks each name up in the text of its section, so a name that the guide does not mention (any more) is an error.
- **Playing** happens after the sections that say "press Play", and once more with a reboot (section 5-3). Buttons are clicked with a real raycast at the place where they are drawn, texts are compared with
  the tables, and screenshots are written to the `Guide` folder of the project. There must be exactly one camera, one EventSystem and one Audio Listener.
- **The object for the editor** (section 1-4), which Lighthouse places in open scenes, is off in batch mode. The check turns it on, because it must not get into Play Mode.
- **`link.xml`** (section 8-6) is only checked for the names of its assemblies. The check builds no player.
- An error in the log, a compile error, or a section that takes longer than five minutes stops the check.

These variants need a graphics device, so they run without `-nographics`.
When you change the guide, change `GuideStages.cs` too. The other languages are compared with the English text by [DocsCheck](../DocsCheck/README.md).

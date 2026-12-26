# Lighthouse Extends — TextTable

Localization service that loads per-language TSV files via `ITextTableLoader` and resolves `{param}` placeholders at runtime. Includes an editor window for managing keys and translations across all scenes and prefabs.

**Version:** 1.1.0 · **Unity:** 6000.0+

---

## Dependencies

| Package | Version |
|---|---|
| lighthouse-extends.language | >= 1.1.0 |
| R3 | >= 1.3.0 |
| UniTask | >= 2.5.10 |
| VContainer | >= 1.17.0 |

---

## Quick Start

### Implement ITextTableLoader

The loader decides where the texts come from. It returns the texts of one language as pairs of key and text.

```csharp
public class MyTextTableLoader : ITextTableLoader
{
    public async UniTask<IReadOnlyDictionary<string, string>> LoadAsync(
        string languageCode, CancellationToken ct)
    {
        // Load the text of this language and return it as pairs of key and text
    }
}
```

The [setup guide (step 3)](https://github.com/lisearcheleeds/Lighthouse/blob/master/Docs/en/setup/step3.md) has a complete implementation that reads the TSV files from StreamingAssets. Unity does not import `.tsv` files as `TextAsset`, so `Resources` and Addressables cannot load them that way.

### Register with VContainer

```csharp
builder.Register<MyTextTableLoader>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<TextTableService>(Lifetime.Singleton).AsImplementedInterfaces();

// Creates the service before the first SetLanguage. Otherwise it misses the change of the language.
builder.RegisterBuildCallback(container => container.Resolve<ITextTableService>());
```

The service also needs the `ILanguageService` of the [Language package](https://github.com/lisearcheleeds/Lighthouse/blob/master/Client/Assets/LighthouseExtends/Language/README.md).

### Usage

```csharp
// Simple lookup
string text = textTableService.GetText(new TextData("HomeTitle"));

// With parameters  (TSV: "Retries: {count}" → "Retries: 3")
string text = textTableService.GetText(
    new TextData("RetryCount", new Dictionary<string, object> { ["count"] = 3 }));
```

### Editor Window

`Lighthouse > TextTable > Open Editor` — view, edit, and validate all keys and translations.

Your edits are not written before you press **Save**. The window asks before it leaves unsaved changes, and keeps them when Unity reloads the scripts. It also asks before it replaces a text that somebody else has changed in the file. **Check Missing** lists the keys whose text is missing in one or more languages. **Add Language** creates a TSV file of the new language for every table.

The **LHTextMeshPro View** tab lists the components of scenes and prefabs. `LHTextMeshPro` appears there when the TextMeshPro package is installed.
To list a component of your own, implement `ITextKeyComponentProvider` in an editor assembly. The window finds the implementation by itself.

---

## Documentation

[https://github.com/lisearcheleeds/Lighthouse](https://github.com/lisearcheleeds/Lighthouse)

## License

[MIT License](https://github.com/lisearcheleeds/Lighthouse/blob/master/LICENSE)

using System;
using System.Collections.Generic;

namespace TldItemSpawner;

internal static partial class UiText
{
    private const string Core = "Item Spawner|Place selected items at your feet|Panel|Text|Inventory|Subcategories|Search name or GEAR_ ID|Clear|Filter · |Reading filters… · {0} results|{0} results · {1} total|Loading items… {0} found|No matching items.|‹ Previous|Next ›|All|Other / uncategorized|Prepared|Calories · high to low|Calories · low to high|Weight · heavy to light|Weight · light to heavy|Sort by name|Select an item|Placing items…|Quantity|Condition|Unavailable|Update entry|Spawn at feet|Catalog|Favorites|Recent|Sets|Loading…|No game icon|Remove favorite|Add favorite|Add to set|Saved sets|New|Set name|No saved sets|Add items from the catalog.|Press again to delete|Delete set|Spawn set|Save set|Interrupted · placed {0}/{1}|Placed {0}/{1}";
    private const string Categories = "All items|Fire starting|First aid|Clothing|Food & drink|Tools|Materials|Decor|Other|Plants|Hides & animal parts|Weapons|Ammo & arrows|Protective gear|Accessories & carry|Flasks & containers|Keys & collectibles|Unique items";
    private const string Filters = "Has condition|No condition|Unique items|Ignition|Tinder|Fuel|Accelerants|Wound care|Pain & sprains|Antibiotics|Herbal remedies|Stimulants & supplements|Head|Face|Neck|Upper body|Hands|Legs|Feet|Accessories|Natural|Human-made|Packaged|Unpackaged prepared food|Drinks|Raw meat & fish|Lighting|Cooking|Repair & crafting|Fishing|Navigation & signals|Harvesting & breaking down|Wood & plants|Fabric & leather|Metal|Animal materials|Minerals & powders|Furniture|Wall decorations|Floor decorations|Props|Documents & collectibles|Electronics|Carry & utility gear|Edible|Medicinal|Crafting materials|Fresh hides|Cured hides|Guts|Feathers|Leather|Rifles|Revolvers|Shotguns|Bows|Knives & spears|Deterrents|Flare guns|Rifle|Revolver|Shotgun|Arrows & parts|Flare rounds|Reloading materials|Camera film|Protective wear|Respirators|Respirator canisters|Carry & transport|Traction & climbing|Insulation|Holsters & tool belts|Insulated flasks|Bottles & canteens|Cans & jerrycans|Recipes|Blueprints|Keys & access cards|Notes & documents|Photos & postcards|Cameras|Permanent upgrades|Special gear";

    private static readonly Dictionary<SpawnerLanguage, Dictionary<string, string>> Translations = new();

    static UiText()
    {
        AddWesternEuropean();
        AddNordicAndEastern();
        AddAsianAndTurkish();
        AddLibraryTools();
    }

    internal static SpawnerLanguage FromGameLanguage(string name) => name.Trim().ToLowerInvariant() switch
    {
        "traditional chinese" or "chinese (traditional)" or "繁體中文" => SpawnerLanguage.TraditionalChinese,
        "simplified chinese" or "chinese (simplified)" or "简体中文" => SpawnerLanguage.SimplifiedChinese,
        "german" => SpawnerLanguage.German,
        "russian" => SpawnerLanguage.Russian,
        "french" or "french (france)" => SpawnerLanguage.French,
        "japanese" => SpawnerLanguage.Japanese,
        "korean" => SpawnerLanguage.Korean,
        "swedish" => SpawnerLanguage.Swedish,
        "turkish" => SpawnerLanguage.Turkish,
        "norwegian" => SpawnerLanguage.Norwegian,
        "spanish" or "spanish (spain)" => SpawnerLanguage.Spanish,
        "portuguese (portugal)" or "portuguese" => SpawnerLanguage.PortuguesePortugal,
        "portuguese (brazil)" or "brazilian portuguese" => SpawnerLanguage.PortugueseBrazil,
        "dutch" => SpawnerLanguage.Dutch,
        "finnish" => SpawnerLanguage.Finnish,
        "italian" => SpawnerLanguage.Italian,
        "polish" => SpawnerLanguage.Polish,
        "ukrainian" => SpawnerLanguage.Ukrainian,
        _ => SpawnerLanguage.English
    };

    internal static string Get(SpawnerLanguage language, string english, string traditionalChinese)
    {
        if (language == SpawnerLanguage.TraditionalChinese)
            return traditionalChinese;
        return Translations.TryGetValue(language, out var messages) && messages.TryGetValue(english, out string? value)
            ? value : english;
    }

    private static void Add(SpawnerLanguage language, string core, string categories, string filters)
    {
        var messages = new Dictionary<string, string>(StringComparer.Ordinal);
        AddGroup(messages, language, Core, core);
        AddGroup(messages, language, Categories, categories);
        AddGroup(messages, language, Filters, filters);
        Translations.Add(language, messages);
    }

    private static void AddGroup(Dictionary<string, string> messages, SpawnerLanguage language, string keys, string text)
    {
        string[] names = keys.Split('|');
        string[] values = text.Split('|');
        if (names.Length != values.Length)
            throw new InvalidOperationException($"Invalid {language} translation group: {values.Length}/{names.Length} messages.");
        for (int i = 0; i < names.Length; i++)
            messages[names[i]] = values[i];
    }
}

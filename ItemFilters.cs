using System;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace TldItemSpawner;

internal enum ItemFacet
{
    All, Other, HasCondition, NoCondition, Unique,
    Ignition, Tinder, Fuel, Accelerant, WoundCare, Pain, Infection, Herbal, Stimulant,
    Head, Face, Neck, UpperBody, Hands, Legs, Feet, Wearable,
    Natural, HumanMade, Packaged, Prepared, Drink, Raw,
    Light, Cookware, Repair, Fishing, Navigation, Harvest,
    Wood, Textile, Metal, Animal, Mineral, Floor, Furniture, Props, Wall,
    Documents, Electronics, Utility, Edible, Crafting, RawHide, CuredHide, Gut, Feather, Leather,
    Rifle, Revolver, Shotgun, Bow, Melee, Deterrent, Flare, Arrows, Reloading, Film,
    Armor, Respirator, AirFilter, Carry, Stability, Insulation, Holster,
    Flask, Bottle, Canister, Recipes, Blueprints, Keys, Photos, Cameras, Upgrades, SpecialGear
}

internal readonly record struct FilterOption(ItemFacet Facet, string Chinese, string English);

internal readonly record struct FoodFacts(bool IsNatural, bool IsPackaged, bool IsDrink, bool IsRaw,
    float? Calories, float? MinimumCalories = null, float? MaximumCalories = null);

internal sealed record GearFilterDetails(FoodFacts? Food, ItemFacet Primary, ItemFacet Detail);

internal static class ItemFilters
{
    private static readonly Dictionary<Category, FilterOption[]> Options = new()
    {
        [Category.All] = new FilterOption[] {
            new(ItemFacet.HasCondition, "有狀況值", "Has condition"),
            new(ItemFacet.NoCondition, "無狀況值", "No condition"),
            new(ItemFacet.Unique, "獨特物品", "Unique items")
        },
        [Category.Fire] = new FilterOption[] {
            new(ItemFacet.Ignition, "點火器", "Ignition"), new(ItemFacet.Tinder, "引火物", "Tinder"),
            new(ItemFacet.Fuel, "燃料", "Fuel"), new(ItemFacet.Accelerant, "助燃劑", "Accelerants")
        },
        [Category.Medicine] = new FilterOption[] {
            new(ItemFacet.WoundCare, "傷口處理", "Wound care"), new(ItemFacet.Pain, "止痛與扭傷", "Pain & sprains"),
            new(ItemFacet.Infection, "抗生素", "Antibiotics"), new(ItemFacet.Herbal, "草藥", "Herbal remedies"),
            new(ItemFacet.Stimulant, "提神與補充劑", "Stimulants & supplements")
        },
        [Category.Clothing] = new FilterOption[] {
            new(ItemFacet.Head, "頭部", "Head"), new(ItemFacet.Face, "臉部", "Face"), new(ItemFacet.Neck, "頸部", "Neck"),
            new(ItemFacet.UpperBody, "上身", "Upper body"), new(ItemFacet.Hands, "手部", "Hands"),
            new(ItemFacet.Legs, "腿部", "Legs"), new(ItemFacet.Feet, "腳部", "Feet"), new(ItemFacet.Wearable, "配件", "Accessories")
        },
        [Category.Food] = new FilterOption[] {
            new(ItemFacet.Natural, "天然", "Natural"), new(ItemFacet.HumanMade, "人造", "Human-made"),
            new(ItemFacet.Packaged, "包裝食品", "Packaged"), new(ItemFacet.Prepared, "非包裝加工食品", "Unpackaged prepared food"),
            new(ItemFacet.Drink, "飲品", "Drinks"), new(ItemFacet.Raw, "生肉與生魚", "Raw meat & fish")
        },
        [Category.Tools] = new FilterOption[] {
            new(ItemFacet.Light, "照明", "Lighting"), new(ItemFacet.Cookware, "烹調", "Cooking"),
            new(ItemFacet.Repair, "修理與製作", "Repair & crafting"), new(ItemFacet.Fishing, "釣魚", "Fishing"),
            new(ItemFacet.Navigation, "導航與訊號", "Navigation & signals"), new(ItemFacet.Harvest, "採集與拆解", "Harvesting & breaking down")
        },
        [Category.Materials] = new FilterOption[] {
            new(ItemFacet.Wood, "木材與植物", "Wood & plants"), new(ItemFacet.Textile, "布料與皮革", "Fabric & leather"),
            new(ItemFacet.Metal, "金屬", "Metal"), new(ItemFacet.Animal, "動物材料", "Animal materials"),
            new(ItemFacet.Mineral, "礦物與粉末", "Minerals & powders")
        },
        [Category.Decor] = new FilterOption[] {
            new(ItemFacet.Furniture, "家具", "Furniture"), new(ItemFacet.Wall, "牆面裝飾", "Wall decorations"),
            new(ItemFacet.Floor, "地面裝飾", "Floor decorations"), new(ItemFacet.Props, "擺設", "Props")
        },
        [Category.Other] = new FilterOption[] {
            new(ItemFacet.Documents, "文件與收藏", "Documents & collectibles"), new(ItemFacet.Electronics, "電器", "Electronics"),
            new(ItemFacet.Utility, "攜行與雜項裝備", "Carry & utility gear")
        },
        [Category.Plants] = new FilterOption[] {
            new(ItemFacet.Edible, "可食用", "Edible"), new(ItemFacet.Herbal, "藥用", "Medicinal"),
            new(ItemFacet.Crafting, "製作材料", "Crafting materials"), new(ItemFacet.Tinder, "引火用", "Tinder")
        },
        [Category.Hides] = new FilterOption[] {
            new(ItemFacet.RawHide, "新鮮毛皮", "Fresh hides"), new(ItemFacet.CuredHide, "已風乾毛皮", "Cured hides"),
            new(ItemFacet.Gut, "腸線", "Guts"), new(ItemFacet.Feather, "羽毛", "Feathers"), new(ItemFacet.Leather, "皮革", "Leather")
        },
        [Category.Weapons] = new FilterOption[] {
            new(ItemFacet.Rifle, "步槍", "Rifles"), new(ItemFacet.Revolver, "左輪手槍", "Revolvers"),
            new(ItemFacet.Shotgun, "霰彈槍", "Shotguns"), new(ItemFacet.Bow, "弓", "Bows"), new(ItemFacet.Melee, "刀與長矛", "Knives & spears"),
            new(ItemFacet.Deterrent, "驅獸用品", "Deterrents"), new(ItemFacet.Flare, "信號槍", "Flare guns")
        },
        [Category.Ammo] = new FilterOption[] {
            new(ItemFacet.Rifle, "步槍", "Rifle"), new(ItemFacet.Revolver, "左輪手槍", "Revolver"),
            new(ItemFacet.Shotgun, "霰彈槍", "Shotgun"), new(ItemFacet.Arrows, "箭矢與零件", "Arrows & parts"),
            new(ItemFacet.Flare, "信號彈", "Flare rounds"), new(ItemFacet.Reloading, "填彈材料", "Reloading materials"),
            new(ItemFacet.Film, "相機底片", "Camera film")
        },
        [Category.Protective] = new FilterOption[] {
            new(ItemFacet.Armor, "防護衣物", "Protective wear"), new(ItemFacet.Respirator, "呼吸防護", "Respirators"),
            new(ItemFacet.AirFilter, "呼吸器濾罐", "Respirator canisters")
        },
        [Category.Accessories] = new FilterOption[] {
            new(ItemFacet.Carry, "負重與運輸", "Carry & transport"), new(ItemFacet.Stability, "抓地與攀爬", "Traction & climbing"),
            new(ItemFacet.Insulation, "保暖", "Insulation"), new(ItemFacet.Holster, "槍套與工具帶", "Holsters & tool belts")
        },
        [Category.Containers] = new FilterOption[] {
            new(ItemFacet.Flask, "保溫瓶", "Insulated flasks"), new(ItemFacet.Bottle, "瓶與水壺", "Bottles & canteens"),
            new(ItemFacet.Canister, "罐與桶", "Cans & jerrycans")
        },
        [Category.Collectibles] = new FilterOption[] {
            new(ItemFacet.Recipes, "食譜", "Recipes"), new(ItemFacet.Blueprints, "藍圖", "Blueprints"),
            new(ItemFacet.Keys, "鑰匙與通行證", "Keys & access cards"), new(ItemFacet.Documents, "筆記與文件", "Notes & documents"),
            new(ItemFacet.Photos, "照片與明信片", "Photos & postcards")
        },
        [Category.Unique] = new FilterOption[] {
            new(ItemFacet.Cameras, "相機", "Cameras"), new(ItemFacet.Upgrades, "永久升級", "Permanent upgrades"),
            new(ItemFacet.Recipes, "食譜", "Recipes"), new(ItemFacet.Blueprints, "藍圖", "Blueprints"),
            new(ItemFacet.SpecialGear, "特殊裝備", "Special gear")
        }
    };

    internal static IReadOnlyList<FilterOption> For(Category category) => Options[category];

    internal static bool UsesPrefab(Category category) => category is Category.Food or Category.Clothing or
        Category.Medicine or Category.Fire or Category.Tools or Category.Weapons or Category.Ammo;

    internal static bool Matches(CatalogItem item, Category category, ItemFacet facet)
    {
        if (facet == ItemFacet.All)
            return true;
        if (category == Category.All)
            return facet switch
            {
                ItemFacet.HasCondition => item.HasCondition,
                ItemFacet.NoCondition => !item.HasCondition,
                ItemFacet.Unique => item.IsUnique,
                _ => false
            };
        if (category == Category.Food)
            return facet switch
            {
                ItemFacet.Natural => item.Filters?.Food is { IsNatural: true },
                ItemFacet.HumanMade => item.Filters?.Food is { IsNatural: false },
                ItemFacet.Packaged => item.Filters?.Food is { IsPackaged: true },
                ItemFacet.Prepared => item.Filters?.Food is { IsNatural: false, IsPackaged: false },
                ItemFacet.Drink => item.Filters?.Food is { IsDrink: true },
                ItemFacet.Raw => item.Filters?.Food is { IsRaw: true },
                ItemFacet.Other => item.Filters?.Food is null,
                _ => false
            };

        ItemFacet actual = category == item.Primary ? item.Filters?.Primary ?? ItemFacet.Other
            : category == item.Detail ? item.Filters?.Detail ?? ItemFacet.Other : ItemFacet.Other;
        return (actual == ItemFacet.Other ? FromItemId(item, category) : actual) == facet;
    }

    internal static GearFilterDetails Read(CatalogItem item, GameObject prefab)
    {
        FoodFacts? food = item.Primary == Category.Food ? ReadFood(prefab) : null;
        ItemFacet primary = item.Primary switch
        {
            Category.Fire => FireFacet(item, prefab),
            Category.Medicine => MedicineFacet(item, prefab),
            Category.Clothing => prefab.GetComponent<ClothingItem>()?.m_Region switch
            {
                ClothingRegion.Head => ItemFacet.Head, ClothingRegion.Face => ItemFacet.Face, ClothingRegion.Neck => ItemFacet.Neck,
                ClothingRegion.Chest => ItemFacet.UpperBody, ClothingRegion.Hands => ItemFacet.Hands, ClothingRegion.Legs => ItemFacet.Legs,
                ClothingRegion.Feet => ItemFacet.Feet, ClothingRegion.Accessory => ItemFacet.Wearable, _ => ItemFacet.Other
            },
            Category.Tools => ToolFacet(prefab),
            _ => ItemFacet.Other
        };
        ItemFacet detail = item.Detail switch
        {
            Category.Weapons => WeaponFacet(prefab),
            Category.Ammo => AmmoFacet(prefab),
            _ => ItemFacet.Other
        };
        return new GearFilterDetails(food, primary, detail);
    }

    internal static GearFilterDetails ReadDecor(DecorationItem decor) => new(null, decor.Category switch
    {
        DecorationCategory.Floor => ItemFacet.Floor,
        DecorationCategory.Furniture => ItemFacet.Furniture,
        DecorationCategory.WallProps => ItemFacet.Wall,
        DecorationCategory.Props => ItemFacet.Props,
        _ => ItemFacet.Other
    }, ItemFacet.Other);

    private static FoodFacts? ReadFood(GameObject prefab)
    {
        var food = prefab.GetComponent<FoodItem>();
        if (food == null)
        {
            var liquid = prefab.GetComponent<LiquidItem>();
            return prefab.GetComponent<WaterSupply>() != null ||
                (liquid != null && liquid.LiquidType != null && liquid.LiquidType.IsDrinkable)
                ? new FoodFacts(true, false, true, false, 0f) : null;
        }

        float total = food.m_CaloriesTotal;
        float? calories = float.IsFinite(total) && total >= 0f ? total : null;
        var facts = new FoodFacts(food.m_IsNatural, food.m_Packaged, food.m_IsDrink, food.m_IsRawMeat, calories);
        var weight = prefab.GetComponent<FoodWeight>();
        if (weight == null)
            return facts;
        float density = weight.m_CaloriesPerKG;
        float min = weight.m_MinWeight.ToQuantity(1f);
        float max = weight.m_MaxWeight.ToQuantity(1f);
        if (!float.IsFinite(density) || !float.IsFinite(min) || !float.IsFinite(max) || density <= 0f || max <= 0f || min > max)
            return facts;
        return facts with
        {
            Calories = (min + max) * 0.5f * density,
            MinimumCalories = min * density,
            MaximumCalories = max * density
        };
    }

    private static ItemFacet FireFacet(CatalogItem item, GameObject prefab)
    {
        if (FromItemId(item, Category.Fire) == ItemFacet.Accelerant)
            return ItemFacet.Accelerant;
        var fuel = prefab.GetComponent<FuelSourceItem>();
        if (fuel != null)
            return fuel.m_IsTinder ? ItemFacet.Tinder : ItemFacet.Fuel;
        return prefab.GetComponent<FireStarterItem>() != null || prefab.GetComponent<MatchesItem>() != null
            ? ItemFacet.Ignition : ItemFacet.Other;
    }

    private static ItemFacet MedicineFacet(CatalogItem item, GameObject prefab)
    {
        var classified = FromItemId(item, Category.Medicine);
        if (classified is ItemFacet.Herbal or ItemFacet.Stimulant)
            return classified;
        var aid = prefab.GetComponent<FirstAidItem>();
        if (aid == null)
            return classified;
        if (aid.m_ProvidesAntibiotics)
            return ItemFacet.Infection;
        if (aid.m_AppliesBandage || aid.m_AppliesSutures || aid.m_CleansWounds)
            return ItemFacet.WoundCare;
        return aid.m_KillsPain || aid.m_StabalizesSprains ? ItemFacet.Pain : classified;
    }

    private static ItemFacet ToolFacet(GameObject prefab)
    {
        if (prefab.GetComponent<CookingPotItem>() != null || prefab.GetComponent<CanOpeningItem>() != null)
            return ItemFacet.Cookware;
        if (prefab.GetComponent<FlashlightItem>() != null || prefab.GetComponent<TorchItem>() != null ||
            prefab.GetComponent<FlareItem>() != null)
            return ItemFacet.Light;
        if (prefab.GetComponent<IceFishingHoleClearItem>() != null)
            return ItemFacet.Fishing;
        if (prefab.GetComponent<SnareItem>() != null)
            return ItemFacet.Harvest;
        if (prefab.GetComponent<HandheldShortwaveItem>() != null)
            return ItemFacet.Navigation;
        return ItemFacet.Other;
    }

    private static ItemFacet WeaponFacet(GameObject prefab)
    {
        var gun = prefab.GetComponent<GunItem>();
        if (gun != null)
            return GunFacet(gun.m_GunType);
        if (prefab.GetComponent<BowItem>() != null)
            return ItemFacet.Bow;
        return prefab.GetComponent<BearSpearItem>() != null ? ItemFacet.Melee : ItemFacet.Other;
    }

    private static ItemFacet AmmoFacet(GameObject prefab)
    {
        var ammo = prefab.GetComponent<AmmoItem>();
        if (ammo != null)
            return GunFacet(ammo.m_AmmoForGunType);
        var casing = prefab.GetComponent<AmmoCasingItem>();
        if (casing != null)
            return GunFacet(casing.m_AmmoForGunType);
        if (prefab.GetComponent<ArrowItem>() != null)
            return ItemFacet.Arrows;
        return prefab.GetComponent<FlareGunRoundItem>() != null ? ItemFacet.Flare : ItemFacet.Other;
    }

    private static ItemFacet GunFacet(GunType type) => type switch
    {
        GunType.Rifle => ItemFacet.Rifle, GunType.Revolver => ItemFacet.Revolver,
        GunType.Shotgun => ItemFacet.Shotgun, GunType.FlareGun => ItemFacet.Flare,
        GunType.Camera => ItemFacet.Film, _ => ItemFacet.Other
    };

    private static ItemFacet FromItemId(CatalogItem item, Category category)
    {
        string id = item.Key.ToLowerInvariant().Replace("_", "");
        if (id.StartsWith("gear", StringComparison.Ordinal))
            id = id[4..];
        return category switch
        {
            Category.Fire => Has(id, "accelerant", "gunpowder") ? ItemFacet.Accelerant
                : Has(id, "tinder", "newspaper", "bark") ? ItemFacet.Tinder
                : Has(id, "match", "firestriker", "magnifying") ? ItemFacet.Ignition
                : Has(id, "wood", "coal", "stick", "peat", "fuel") ? ItemFacet.Fuel : ItemFacet.Other,
            Category.Medicine => Has(id, "rosehip", "reishi", "birchbark", "burdock", "oldmansbeard") ? ItemFacet.Herbal
                : Has(id, "stim", "caffeine", "vitaminc") ? ItemFacet.Stimulant
                : Has(id, "antibiotic") ? ItemFacet.Infection : Has(id, "painkiller", "splint") ? ItemFacet.Pain
                : Has(id, "bandage", "antiseptic", "hydrogenperoxide", "suture") ? ItemFacet.WoundCare : ItemFacet.Other,
            Category.Tools => Has(id, "lantern", "torch", "flashlight", "flare", "lamp") ? ItemFacet.Light
                : Has(id, "pan", "cookingpot", "canopener", "skillet") ? ItemFacet.Cookware
                : Has(id, "kit", "whetstone", "tool", "sharpen", "woodwork") ? ItemFacet.Repair
                : Has(id, "fish", "lure", "bait", "tipup", "hook") ? ItemFacet.Fishing
                : Has(id, "map", "shortwave", "compass", "spraypaint", "charcoal") ? ItemFacet.Navigation
                : Has(id, "saw", "hatch", "hammer", "knife", "pry", "harvest") ? ItemFacet.Harvest : ItemFacet.Other,
            Category.Materials => Has(id, "feather", "gut", "pelt", "hide", "antler") ? ItemFacet.Animal
                : Has(id, "leather", "cloth", "thread", "linen", "canvas", "fabric") ? ItemFacet.Textile
                : Has(id, "metal", "lead", "bullet", "nail", "wire", "barstock", "batter") ? ItemFacet.Metal
                : Has(id, "wood", "bark", "sapling", "stick", "acorn", "shaft") ? ItemFacet.Wood
                : Has(id, "salt", "coal", "sulfur", "sulphur", "stumpremover", "powder", "stone") ? ItemFacet.Mineral : ItemFacet.Other,
            Category.Other => item.Detail == Category.Collectibles || Has(id, "note", "letter", "book", "journal") ? ItemFacet.Documents
                : Has(id, "radio", "camera", "battery", "transponder", "signal") ? ItemFacet.Electronics
                : item.Detail is Category.Accessories or Category.Containers || Has(id, "rope", "bag", "case", "pack") ? ItemFacet.Utility : ItemFacet.Other,
            Category.Plants => Has(id, "tinder") ? ItemFacet.Tinder
                : Has(id, "rosehip", "reishi", "birchbark", "burdock", "oldmansbeard", "lichen") ? ItemFacet.Herbal
                : Has(id, "acorn", "cattail", "potato", "carrot") ? ItemFacet.Edible
                : Has(id, "sapling", "resin", "spruce") ? ItemFacet.Crafting : ItemFacet.Other,
            Category.Hides => Has(id, "gut") ? ItemFacet.Gut : Has(id, "feather") ? ItemFacet.Feather
                : Has(id, "leather") && !Has(id, "hide") ? ItemFacet.Leather
                : Has(id, "dried", "cured") ? ItemFacet.CuredHide : Has(id, "pelt", "hide") ? ItemFacet.RawHide : ItemFacet.Other,
            Category.Weapons => Has(id, "noisemaker", "bearspray") ? ItemFacet.Deterrent
                : Has(id, "rifle") ? ItemFacet.Rifle : Has(id, "revolver") ? ItemFacet.Revolver : Has(id, "shotgun") ? ItemFacet.Shotgun
                : Has(id, "flaregun") ? ItemFacet.Flare : Has(id, "bow") ? ItemFacet.Bow
                : Has(id, "knife", "spear") ? ItemFacet.Melee : ItemFacet.Other,
            Category.Ammo => Has(id, "filmbox", "filmstock") ? ItemFacet.Film : Has(id, "arrow") ? ItemFacet.Arrows
                : Has(id, "rifle") ? ItemFacet.Rifle : Has(id, "revolver") ? ItemFacet.Revolver : Has(id, "shotgun") ? ItemFacet.Shotgun
                : Has(id, "flare") ? ItemFacet.Flare : Has(id, "bullet", "gunpowder") ? ItemFacet.Reloading : ItemFacet.Other,
            Category.Protective => Has(id, "canister", "filter") ? ItemFacet.AirFilter
                : Has(id, "respirator", "gasmask") ? ItemFacet.Respirator : Has(id, "vest", "hardhat", "miner") ? ItemFacet.Armor : ItemFacet.Other,
            Category.Accessories => Has(id, "holster", "scabbard", "sling", "toolbelt") ? ItemFacet.Holster
                : Has(id, "crampon") ? ItemFacet.Stability : Has(id, "wrap", "insulation") ? ItemFacet.Insulation
                : Has(id, "pack", "bag", "satchel", "travois") ? ItemFacet.Carry : ItemFacet.Other,
            Category.Containers => Has(id, "flask", "thermos") ? ItemFacet.Flask
                : Has(id, "bottle", "canteen") ? ItemFacet.Bottle : Has(id, "can", "bucket", "pot") ? ItemFacet.Canister : ItemFacet.Other,
            Category.Collectibles or Category.Unique => Has(id, "recipe") ? ItemFacet.Recipes : Has(id, "blueprint") ? ItemFacet.Blueprints
                : category == Category.Unique ? (Has(id, "camera") ? ItemFacet.Cameras
                    : Has(id, "technicalbackpack") ? ItemFacet.Upgrades : ItemFacet.SpecialGear)
                : Has(id, "postcard", "photo", "polaroid") ? ItemFacet.Photos
                : Has(id, "key", "accesscard", "keycard") ? ItemFacet.Keys
                : Has(id, "note", "letter", "journal", "memento", "paper") ? ItemFacet.Documents : ItemFacet.Other,
            _ => ItemFacet.Other
        };
    }

    private static bool Has(string value, params string[] parts)
    {
        foreach (string part in parts)
        {
            if (value.Contains(part, StringComparison.Ordinal))
                return true;
        }
        return false;
    }
}

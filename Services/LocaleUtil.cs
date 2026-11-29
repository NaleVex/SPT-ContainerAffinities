using EFT;
using EFT.HandBook;
using EFT.InventoryLogic;

namespace ContainerFilterLists.Services
{
    public static class LocaleUtil
    {
        public static string Localize(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return key;
            }

            try
            {
                string text = key.Localized();
                if (!string.IsNullOrEmpty(text) && text != key)
                {
                    return text;
                }

                return text ?? key;
            }
            catch
            {
                return key;
            }
        }

        public static string HandbookNodeName(HandbookNode node)
        {
            if (node?.Data == null)
            {
                return "?";
            }

            try
            {
                if (node.Data.Type == ENodeType.Item)
                {
                    // Prefer full name so ammo shows "5.56x45mm M855" instead of just "M855".
                    string fullName = SafeLocalizedName(node.Id);
                    if (!string.IsNullOrEmpty(fullName) && !LooksLikeLocaleKey(fullName))
                    {
                        return fullName;
                    }

                    string shortName = SafeLocalizedShortName(node.Id);
                    if (!string.IsNullOrEmpty(shortName) && !LooksLikeLocaleKey(shortName))
                    {
                        return shortName;
                    }
                }

                if (!string.IsNullOrEmpty(node.Data.Name))
                {
                    string localized = node.Data.Name.Localized();
                    if (!string.IsNullOrEmpty(localized) && !LooksLikeLocaleKey(localized))
                    {
                        return localized;
                    }
                }
            }
            catch
            {
                // fall through
            }

            return node.Data.Name ?? node.Id;
        }

        /// <summary>Full + short name for search matching (visual filter only).</summary>
        public static string HandbookNodeSearchText(HandbookNode node)
        {
            if (node?.Data == null)
            {
                return string.Empty;
            }

            string display = HandbookNodeName(node) ?? string.Empty;
            if (node.Data.Type != ENodeType.Item)
            {
                return display;
            }

            try
            {
                string shortName = SafeLocalizedShortName(node.Id);
                if (!string.IsNullOrEmpty(shortName)
                    && !LooksLikeLocaleKey(shortName)
                    && display.IndexOf(shortName, System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return display + " " + shortName;
                }
            }
            catch
            {
                // ignore
            }

            return display;
        }

        public static string ItemShortName(Item item)
        {
            if (item == null)
            {
                return "?";
            }

            try
            {
                string name = LocalizationExtensions.LocalizedShortName(item);
                if (!string.IsNullOrEmpty(name) && !LooksLikeLocaleKey(name))
                {
                    return name;
                }

                return Localize(item.ShortName);
            }
            catch
            {
                return item.ShortName ?? item.Id;
            }
        }

        private static string SafeLocalizedName(string id)
        {
            try
            {
                return LocalizationExtensions.LocalizedName((MongoID)id);
            }
            catch
            {
                try
                {
                    return (id + " Name").Localized();
                }
                catch
                {
                    return null;
                }
            }
        }

        private static string SafeLocalizedShortName(string id)
        {
            try
            {
                return LocalizationExtensions.LocalizedShortName((MongoID)id);
            }
            catch
            {
                try
                {
                    return (id + " ShortName").Localized();
                }
                catch
                {
                    return null;
                }
            }
        }

        private static bool LooksLikeLocaleKey(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return true;
            }

            // Unresolved keys look like "54527a984bdc2d4e668b4567 Name"
            return text.EndsWith(" Name") || text.EndsWith(" ShortName");
        }
    }
}

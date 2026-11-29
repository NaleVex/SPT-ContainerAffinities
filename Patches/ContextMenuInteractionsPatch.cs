using System;
using System.Reflection;
using Comfort.Common;
using ContainerFilterLists.Services;
using ContainerFilterLists.UI;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPT.Reflection.Patching;

namespace ContainerFilterLists.Patches
{
    public sealed class ContextMenuInteractionsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.GetItemContextInteractions));
        }

        [PatchPostfix]
        private static void Postfix(ItemContext itemContext, object __result)
        {
            if (!Plugin.Settings.Enabled.Value || __result == null || itemContext?.Item == null)
            {
                return;
            }

            if (InventoryLocator.InRaid())
            {
                return;
            }

            Item item = itemContext.Item;
            if (!InventoryLocator.IsCaseContainer(item))
            {
                return;
            }

            InventoryController controller = InventoryLocator.GetInventoryController();
            Stash stash = InventoryLocator.GetStash(controller);
            if (stash == null)
            {
                return;
            }

            bool underStash = InventoryLocator.IsDirectChildOfStash(item, stash);
            if (!underStash)
            {
                try
                {
                    underStash = item.IsChildOf(stash) || item.GetRootItem() == stash;
                }
                catch
                {
                    underStash = false;
                }
            }

            if (!underStash)
            {
                return;
            }

            try
            {
                MethodInfo remove = AccessTools.Method(__result.GetType(), "RemoveDynamicInteraction", new[] { typeof(string) });
                remove?.Invoke(__result, new object[] { "Affinities" });
                remove?.Invoke(__result, new object[] { "Edit container affinities" });
                remove?.Invoke(__result, new object[] { "Edit container filter" });

                MethodInfo add = AccessTools.Method(__result.GetType(), "method_2", new[]
                {
                    typeof(string), typeof(string), typeof(Action), typeof(UnityEngine.Sprite)
                });

                if (add == null)
                {
                    return;
                }

                Item caseItem = item;
                add.Invoke(__result, new object[]
                {
                    "cfl:edit-filter",
                    "Affinities",
                    (Action)(() => FilterEditorWindow.Open(caseItem as CompoundItem)),
                    IconLoader.ContextFilterIcon
                });
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"Could not add Affinities menu item: {ex.Message}");
            }
        }
    }
}

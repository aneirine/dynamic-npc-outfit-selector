using System;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcOutfitSelector
{
    internal sealed class GmcmLink
    {
        private const string GmcmId = "spacechase0.GenericModConfigMenu";

        private readonly IModRegistry registry;
        private readonly IManifest manifest;
        private IClickableMenu lastShownPage;

        public GmcmLink(IModRegistry registry, IManifest manifest)
        {
            this.registry = registry;
            this.manifest = manifest;
        }

        // Null until GMCM has loaded, or when it isn't installed.
        public IGenericModConfigMenuApi Api => this.registry.GetApi<IGenericModConfigMenuApi>(GmcmId);

        public static bool IsGmcmMenu(IClickableMenu menu) => menu?.GetType().Name.Contains("ModConfigMenu") == true;

        // Null when this GMCM version has no way to tell.
        public bool? IsOwnPageOpen()
        {
            var api = this.registry.GetApi<IGenericModConfigMenuCurrentMenuApi>(GmcmId);
            if (api is null)
            {
                return null;
            }
            return api.TryGetCurrentMenu(out IManifest mod, out _)
                && mod?.UniqueID.Equals(this.manifest.UniqueID, StringComparison.OrdinalIgnoreCase) == true;
        }

        public bool IsOwnPage(IClickableMenu openedMenu) => this.IsOwnPageOpen() ?? ReferenceEquals(openedMenu, this.lastShownPage);

        public void ShowOwnPage()
        {
            this.Api.OpenModMenu(this.manifest);
            this.lastShownPage = FindOpenMenu();
        }

        // GMCM sits under the title menu, or as a child of the pause menu.
        public static IClickableMenu FindOpenMenu()
        {
            IClickableMenu menu = Game1.activeClickableMenu is TitleMenu ? TitleMenu.subMenu : Game1.activeClickableMenu;
            while (menu?.GetChildMenu() is IClickableMenu child)
            {
                menu = child;
            }
            return IsGmcmMenu(menu) ? menu : null;
        }
    }
}

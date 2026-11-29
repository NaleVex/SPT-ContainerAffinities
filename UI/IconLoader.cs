using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace ContainerFilterLists.UI
{
    public static class IconLoader
    {
        private static Sprite _icon;
        private static Sprite _contextIcon;

        public static Sprite FilterIcon
        {
            get
            {
                if (_icon == null)
                {
                    _icon = LoadEmbeddedPng("ContainerFilterLists.Assets.filter-icon.png");
                }

                return _icon;
            }
        }

        /// <summary>White thick funnel for Tarkov context-menu rows.</summary>
        public static Sprite ContextFilterIcon
        {
            get
            {
                if (_contextIcon == null)
                {
                    _contextIcon = LoadEmbeddedPng("ContainerFilterLists.Assets.context-filter-icon.png");
                }

                return _contextIcon;
            }
        }

        private static Sprite LoadEmbeddedPng(string resourceName)
        {
            try
            {
                Assembly assembly = Assembly.GetExecutingAssembly();
                using Stream stream = assembly.GetManifestResourceStream(resourceName);
                if (stream == null)
                {
                    Plugin.Log?.LogWarning($"Missing embedded icon: {resourceName}");
                    return null;
                }

                byte[] bytes = new byte[stream.Length];
                int read = 0;
                while (read < bytes.Length)
                {
                    int n = stream.Read(bytes, read, bytes.Length - read);
                    if (n <= 0)
                    {
                        break;
                    }

                    read += n;
                }

                Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
                if (!ImageConversion.LoadImage(texture, bytes, markNonReadable: false))
                {
                    return null;
                }

                texture.filterMode = FilterMode.Bilinear;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
                return Sprite.Create(
                    texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f),
                    pixelsPerUnit: 100f,
                    extrude: 0,
                    meshType: SpriteMeshType.FullRect);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"IconLoader failed: {ex}");
                return null;
            }
        }
    }
}

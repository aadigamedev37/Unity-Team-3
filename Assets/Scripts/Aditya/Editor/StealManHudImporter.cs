using UnityEngine;
using UnityEditor;
using System.IO;

namespace StealMan.EditorScripts
{
    public static class StealManHudImporter
    {
        [MenuItem("StealMan/HUD/Configure HUD Sprites")]
        public static void ConfigureAllHudSprites()
        {
            string[] hudFolders = new string[]
            {
                "Assets/UI/StealMan_HUD",
                "Assets/Resources/StealMan_HUD"
            };

            int count = 0;

            foreach (var hudFolder in hudFolders)
            {
                if (!Directory.Exists(hudFolder)) continue;

                string[] files = Directory.GetFiles(hudFolder, "*.png");

                foreach (var filePath in files)
                {
                    string assetPath = filePath.Replace('\\', '/');
                    var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (importer != null)
                    {
                        bool modified = false;

                        if (importer.textureType != TextureImporterType.Sprite)
                        {
                            importer.textureType = TextureImporterType.Sprite;
                            modified = true;
                        }

                        if (importer.spriteImportMode != SpriteImportMode.Single)
                        {
                            importer.spriteImportMode = SpriteImportMode.Single;
                            modified = true;
                        }

                        if (!importer.alphaIsTransparency)
                        {
                            importer.alphaIsTransparency = true;
                            modified = true;
                        }

                        if (importer.mipmapEnabled)
                        {
                            importer.mipmapEnabled = false;
                            modified = true;
                        }

                        // 9-slice borders for panel frames
                        string fileName = Path.GetFileNameWithoutExtension(assetPath);
                        if (fileName == "hud_directive_panel" || fileName == "hud_ammo_panel")
                        {
                            importer.spriteBorder = new Vector4(28, 28, 28, 28);
                            modified = true;
                        }
                        else if (fileName == "hud_health_frame" || fileName == "hud_focus_frame")
                        {
                            importer.spriteBorder = new Vector4(12, 12, 12, 12);
                            modified = true;
                        }

                        var defaultSettings = importer.GetDefaultPlatformTextureSettings();
                        if (defaultSettings.textureCompression != TextureImporterCompression.Uncompressed)
                        {
                            defaultSettings.textureCompression = TextureImporterCompression.Uncompressed;
                            importer.SetPlatformTextureSettings(defaultSettings);
                            modified = true;
                        }

                        var androidSettings = importer.GetPlatformTextureSettings("Android");
                        if (!androidSettings.overridden || androidSettings.format != TextureImporterFormat.ASTC_6x6)
                        {
                            androidSettings.name = "Android";
                            androidSettings.overridden = true;
                            androidSettings.format = TextureImporterFormat.ASTC_6x6;
                            importer.SetPlatformTextureSettings(androidSettings);
                            modified = true;
                        }

                        if (modified)
                        {
                            importer.SaveAndReimport();
                            count++;
                        }
                    }
                }
            }

            AssetDatabase.Refresh();
            Debug.Log($"[StealManHudImporter] Configured {count} sprites across HUD folders with Sprite type, alpha transparency, and Android ASTC 6x6!");
        }
    }
}

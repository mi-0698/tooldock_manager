using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ToolDock.UI
{
    public static class ToolDockStyles
    {
        private static bool _initialized;
        private static bool _lastProSkin;

        private static Texture2D _cardBgTex;
        private static Texture2D _cardUninstalledBgTex;
        private static Texture2D _drawerBgTex;
        private static Texture2D _sidebarBgTex;
        private static Texture2D _groupHeaderBgTex;
        private static Texture2D _selectedNavBgTex;
        private static Texture2D _pillBgTex;
        private static Texture2D _defaultMainRowTex;
        private static Texture2D _defaultSettingsRowTex;
        private static Texture2D _pinMainActiveTex;
        private static Texture2D _pinSettingsActiveTex;

        public static GUIStyle CardBox;
        public static GUIStyle CardUninstalledBox;
        public static GUIStyle DrawerBox;
        public static GUIStyle DefaultMainRowBox;
        public static GUIStyle DefaultSettingsRowBox;
        public static GUIStyle DefaultMainBadge;
        public static GUIStyle DefaultSettingsBadge;
        public static GUIStyle PinMainActiveButton;
        public static GUIStyle PinSettingsActiveButton;
        public static GUIStyle SidebarBox;
        public static GUIStyle GroupHeaderButton;
        public static GUIStyle ToolTitleLabel;
        public static GUIStyle ToolTitleDimLabel;
        public static GUIStyle SubtleLabel;
        public static GUIStyle VersionBadge;
        public static GUIStyle StatusBadge;
        public static GUIStyle StarButton;
        public static GUIStyle PrimaryLaunchButton;
        public static GUIStyle IconActionButton;
        public static GUIStyle SidebarSectionHeader;
        public static GUIStyle SidebarItemButton;
        public static GUIStyle SidebarItemSelectedButton;
        public static GUIStyle TagPillButton;
        public static GUIStyle AddTagMiniButton;
        public static GUIStyle SubmenuItemButton;
        public static GUIStyle MiniPinButton;
        public static GUIStyle CompactFilterButton;
        public static GUIStyle CompactFilterSelectedButton;
        public static GUIStyle EmptyStateLabel;

        private static Texture _gearTex;
        private static Texture _refreshTex;
        private static Texture _editTex;
        private static Texture _plusTex;
        private static Texture _menuTex;
        private static Texture _starOnTex;
        private static Texture _starOffTex;

        public static GUIContent GearIcon(string tooltip) => MakeIconContent(_gearTex, "設", tooltip);
        public static GUIContent RefreshIcon(string tooltip) => MakeIconContent(_refreshTex, "更新", tooltip);
        public static GUIContent EditIcon(string tooltip) => MakeIconContent(_editTex, "編集", tooltip);
        public static GUIContent PlusIcon(string tooltip) => MakeIconContent(_plusTex, "+", tooltip);
        public static GUIContent MenuIcon(string tooltip) => MakeIconContent(_menuTex, "≡", tooltip);
        public static GUIContent StarIcon(bool isFav, string tooltip) =>
            MakeIconContent(isFav ? _starOnTex : _starOffTex, isFav ? "★" : "☆", tooltip);

        private static GUIContent MakeIconContent(Texture tex, string fallbackText, string tooltip)
        {
            return tex != null
                ? new GUIContent(tex, tooltip)
                : new GUIContent(fallbackText, tooltip);
        }

        private static Texture LoadBuiltInIcon(params string[] names)
        {
            bool prevLog = Debug.unityLogger.logEnabled;
            Debug.unityLogger.logEnabled = false;
            try
            {
                for (int i = 0; i < names.Length; i++)
                {
                    var content = EditorGUIUtility.IconContent(names[i]);
                    if (content != null && content.image != null)
                    {
                        return content.image;
                    }
                }
            }
            catch
            {
                // Ignore missing icon lookup
            }
            finally
            {
                Debug.unityLogger.logEnabled = prevLog;
            }
            return null;
        }

        public static Color FavoriteGoldColor => new Color(1.0f, 0.78f, 0.22f, 1.0f);
        public static Color AccentBlueColor => EditorGUIUtility.isProSkin
            ? new Color(0.32f, 0.64f, 1.0f, 1.0f)
            : new Color(0.14f, 0.44f, 0.85f, 1.0f);
        public static Color SubtleTextColor => EditorGUIUtility.isProSkin
            ? new Color(0.65f, 0.67f, 0.72f, 1.0f)
            : new Color(0.35f, 0.37f, 0.42f, 1.0f);
        public static Color WarningColor => EditorGUIUtility.isProSkin
            ? new Color(1.0f, 0.72f, 0.32f, 1.0f)
            : new Color(0.75f, 0.42f, 0.05f, 1.0f);

        private static readonly Dictionary<string, Texture2D> SolidTexCache = new Dictionary<string, Texture2D>();

        public static void EnsureInitialized()
        {
            if (_initialized &&
                _lastProSkin == EditorGUIUtility.isProSkin &&
                _cardBgTex != null &&
                _sidebarBgTex != null &&
                CardBox != null)
            {
                return;
            }

            _initialized = true;
            _lastProSkin = EditorGUIUtility.isProSkin;
            bool dark = EditorGUIUtility.isProSkin;

            _gearTex = dark
                ? LoadBuiltInIcon("d_Settings", "d_SettingsIcon", "d__Popup", "SettingsIcon", "_Popup")
                : LoadBuiltInIcon("Settings", "SettingsIcon", "_Popup", "d_Settings");
            _refreshTex = dark
                ? LoadBuiltInIcon("d_Refresh", "Refresh")
                : LoadBuiltInIcon("Refresh", "d_Refresh");
            _editTex = dark
                ? LoadBuiltInIcon("d_editicon.sml", "editicon.sml")
                : LoadBuiltInIcon("editicon.sml", "d_editicon.sml");
            _plusTex = dark
                ? LoadBuiltInIcon("d_Toolbar Plus", "Toolbar Plus")
                : LoadBuiltInIcon("Toolbar Plus", "d_Toolbar Plus");
            _menuTex = dark
                ? LoadBuiltInIcon("d__Menu", "_Menu")
                : LoadBuiltInIcon("_Menu", "d__Menu");
            _starOnTex = CreateStarTexture(64, true, dark);
            _starOffTex = CreateStarTexture(64, false, dark);

            _cardBgTex = MakeSolidTex(dark ? new Color(0.245f, 0.252f, 0.270f, 1f) : new Color(0.86f, 0.87f, 0.89f, 1f));
            _cardUninstalledBgTex = MakeSolidTex(dark ? new Color(0.205f, 0.210f, 0.220f, 1f) : new Color(0.80f, 0.81f, 0.83f, 1f));
            _drawerBgTex = MakeSolidTex(dark ? new Color(0.195f, 0.202f, 0.218f, 1f) : new Color(0.81f, 0.82f, 0.85f, 1f));
            _sidebarBgTex = MakeSolidTex(dark ? new Color(0.195f, 0.200f, 0.212f, 1f) : new Color(0.82f, 0.83f, 0.85f, 1f));
            _groupHeaderBgTex = MakeSolidTex(dark ? new Color(0.175f, 0.185f, 0.205f, 1f) : new Color(0.76f, 0.78f, 0.82f, 1f));
            _selectedNavBgTex = MakeSolidTex(dark ? new Color(0.22f, 0.42f, 0.68f, 0.85f) : new Color(0.24f, 0.50f, 0.85f, 0.90f));
            _pillBgTex = MakeSolidTex(dark ? new Color(0.30f, 0.32f, 0.36f, 1f) : new Color(0.75f, 0.77f, 0.80f, 1f));
            _defaultMainRowTex = MakeSolidTex(dark ? new Color(0.18f, 0.30f, 0.46f, 0.42f) : new Color(0.72f, 0.84f, 0.98f, 0.55f));
            _defaultSettingsRowTex = MakeSolidTex(dark ? new Color(0.16f, 0.36f, 0.30f, 0.42f) : new Color(0.72f, 0.92f, 0.84f, 0.55f));
            _pinMainActiveTex = MakePressedButtonTex(
                dark ? new Color(0.16f, 0.36f, 0.64f, 1f) : new Color(0.18f, 0.44f, 0.78f, 1f),
                dark ? new Color(0.08f, 0.16f, 0.30f, 1f) : new Color(0.10f, 0.24f, 0.46f, 1f));
            _pinSettingsActiveTex = MakePressedButtonTex(
                dark ? new Color(0.14f, 0.44f, 0.32f, 1f) : new Color(0.14f, 0.50f, 0.34f, 1f),
                dark ? new Color(0.06f, 0.20f, 0.14f, 1f) : new Color(0.08f, 0.28f, 0.18f, 1f));

            CardBox = new GUIStyle(GUI.skin.box)
            {
                margin = new RectOffset(4, 4, 3, 3),
                padding = new RectOffset(8, 8, 6, 6),
                normal = { background = _cardBgTex }
            };

            CardUninstalledBox = new GUIStyle(CardBox)
            {
                normal = { background = _cardUninstalledBgTex }
            };

            DrawerBox = new GUIStyle(GUI.skin.box)
            {
                margin = new RectOffset(10, 4, 0, 4),
                padding = new RectOffset(6, 6, 4, 4),
                normal = { background = _drawerBgTex }
            };

            DefaultMainRowBox = new GUIStyle(GUIStyle.none)
            {
                margin = new RectOffset(0, 0, 1, 1),
                padding = new RectOffset(4, 2, 1, 1),
                normal = { background = _defaultMainRowTex }
            };

            DefaultSettingsRowBox = new GUIStyle(GUIStyle.none)
            {
                margin = new RectOffset(0, 0, 1, 1),
                padding = new RectOffset(4, 2, 1, 1),
                normal = { background = _defaultSettingsRowTex }
            };

            DefaultMainBadge = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 9,
                fontStyle = FontStyle.Bold,
                fixedHeight = 16f,
                padding = new RectOffset(4, 4, 0, 1),
                margin = new RectOffset(2, 4, 2, 2),
                normal =
                {
                    background = GetSolidColorTexture(dark ? new Color(0.22f, 0.46f, 0.78f, 0.85f) : new Color(0.20f, 0.48f, 0.85f, 0.90f)),
                    textColor = Color.white
                }
            };

            DefaultSettingsBadge = new GUIStyle(DefaultMainBadge)
            {
                normal =
                {
                    background = GetSolidColorTexture(dark ? new Color(0.18f, 0.54f, 0.40f, 0.85f) : new Color(0.14f, 0.56f, 0.38f, 0.90f)),
                    textColor = Color.white
                }
            };

            SidebarBox = new GUIStyle(GUIStyle.none)
            {
                padding = new RectOffset(6, 6, 6, 6),
                normal = { background = _sidebarBgTex }
            };

            GroupHeaderButton = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(8, 8, 5, 5),
                margin = new RectOffset(4, 4, 6, 2),
                fixedHeight = 24f,
                normal = { background = _groupHeaderBgTex, textColor = dark ? new Color(0.88f, 0.91f, 0.96f) : new Color(0.12f, 0.14f, 0.18f) }
            };

            ToolTitleLabel = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                margin = new RectOffset(2, 4, 1, 1)
            };

            ToolTitleDimLabel = new GUIStyle(ToolTitleLabel)
            {
                normal = { textColor = SubtleTextColor }
            };

            SubtleLabel = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                normal = { textColor = SubtleTextColor }
            };

            VersionBadge = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(4, 4, 1, 1),
                margin = new RectOffset(2, 2, 3, 2),
                normal = { textColor = SubtleTextColor }
            };

            StatusBadge = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(5, 5, 1, 1),
                margin = new RectOffset(2, 4, 3, 2),
                normal = { background = _pillBgTex, textColor = WarningColor }
            };

            StarButton = new GUIStyle(GUIStyle.none)
            {
                alignment = TextAnchor.MiddleCenter,
                fixedWidth = 22f,
                fixedHeight = 22f,
                margin = new RectOffset(0, 2, 0, 0),
                padding = new RectOffset(2, 2, 2, 2),
                imagePosition = ImagePosition.ImageOnly
            };

            PrimaryLaunchButton = new GUIStyle(GUI.skin.button)
            {
                fontStyle = FontStyle.Bold,
                fixedHeight = 22f,
                padding = new RectOffset(10, 10, 1, 2),
                margin = new RectOffset(2, 2, 0, 0)
            };

            IconActionButton = new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleCenter,
                fixedHeight = 22f,
                fixedWidth = 26f,
                padding = new RectOffset(2, 2, 1, 2),
                margin = new RectOffset(1, 1, 0, 0)
            };

            SidebarSectionHeader = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                margin = new RectOffset(4, 4, 10, 3),
                normal = { textColor = SubtleTextColor }
            };

            SidebarItemButton = new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(8, 6, 4, 4),
                margin = new RectOffset(2, 2, 1, 1),
                fixedHeight = 23f,
                clipping = TextClipping.Clip
            };

            SidebarItemSelectedButton = new GUIStyle(SidebarItemButton)
            {
                fontStyle = FontStyle.Bold,
                normal = { background = _selectedNavBgTex, textColor = Color.white },
                hover = { background = _selectedNavBgTex, textColor = Color.white }
            };

            TagPillButton = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 10,
                padding = new RectOffset(6, 6, 2, 2),
                margin = new RectOffset(2, 2, 2, 1),
                fixedHeight = 18f,
                normal = { background = _pillBgTex, textColor = Color.white }
            };

            AddTagMiniButton = new GUIStyle(EditorStyles.miniButton)
            {
                fontSize = 10,
                fixedHeight = 18f,
                padding = new RectOffset(5, 5, 0, 1),
                margin = new RectOffset(2, 2, 2, 1)
            };

            SubmenuItemButton = new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(4, 4, 2, 2),
                margin = new RectOffset(0, 2, 1, 1),
                fixedHeight = 20f,
                clipping = TextClipping.Clip
            };

            MiniPinButton = new GUIStyle(EditorStyles.miniButton)
            {
                fontSize = 10,
                fixedHeight = 18f,
                padding = new RectOffset(4, 4, 0, 1),
                margin = new RectOffset(1, 1, 1, 1)
            };

            PinMainActiveButton = new GUIStyle(EditorStyles.miniButton)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                fixedHeight = 18f,
                padding = new RectOffset(4, 4, 0, 1),
                margin = new RectOffset(1, 1, 1, 1),
                border = new RectOffset(2, 2, 2, 2),
                normal = { background = _pinMainActiveTex, textColor = Color.white },
                hover = { background = _pinMainActiveTex, textColor = Color.white },
                active = { background = _pinMainActiveTex, textColor = Color.white }
            };

            PinSettingsActiveButton = new GUIStyle(PinMainActiveButton)
            {
                normal = { background = _pinSettingsActiveTex, textColor = Color.white },
                hover = { background = _pinSettingsActiveTex, textColor = Color.white },
                active = { background = _pinSettingsActiveTex, textColor = Color.white }
            };

            CompactFilterButton = new GUIStyle(EditorStyles.miniButton)
            {
                fixedHeight = 21f,
                padding = new RectOffset(7, 7, 1, 1),
                margin = new RectOffset(2, 2, 2, 2)
            };

            CompactFilterSelectedButton = new GUIStyle(CompactFilterButton)
            {
                fontStyle = FontStyle.Bold,
                normal = { background = _selectedNavBgTex, textColor = Color.white }
            };

            EmptyStateLabel = new GUIStyle(EditorStyles.centeredGreyMiniLabel)
            {
                fontSize = 12,
                wordWrap = true,
                padding = new RectOffset(16, 16, 24, 24)
            };
        }

        public static Texture2D GetSolidColorTexture(Color color)
        {
            string key = ColorUtility.ToHtmlStringRGBA(color);
            if (SolidTexCache.TryGetValue(key, out var tex) && tex != null)
            {
                return tex;
            }
            tex = MakeSolidTex(color);
            SolidTexCache[key] = tex;
            return tex;
        }

        public static GUIStyle CreateTagPillStyle(Color tagColor)
        {
            Color bg = new Color(tagColor.r, tagColor.g, tagColor.b, EditorGUIUtility.isProSkin ? 0.34f : 0.78f);
            Color txt = EditorGUIUtility.isProSkin
                ? Color.Lerp(tagColor, Color.white, 0.62f)
                : Color.white;

            return new GUIStyle(TagPillButton)
            {
                normal = { background = GetSolidColorTexture(bg), textColor = txt },
                hover = { background = GetSolidColorTexture(new Color(tagColor.r, tagColor.g, tagColor.b, 0.55f)), textColor = Color.white }
            };
        }

        private static Texture2D MakeSolidTex(Color color)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakePressedButtonTex(Color fill, Color border)
        {
            const int size = 12;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point
            };
            Color innerTopShadow = Color.Lerp(fill, Color.black, 0.25f);
            Color innerBottomHighlight = Color.Lerp(fill, Color.white, 0.08f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isOuter = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                    if (isOuter)
                    {
                        tex.SetPixel(x, y, border);
                    }
                    else if (y == size - 2 || x == 1)
                    {
                        // Top/left inner shadow gives a sunken "pressed-in" feel
                        tex.SetPixel(x, y, innerTopShadow);
                    }
                    else if (y == 1)
                    {
                        tex.SetPixel(x, y, innerBottomHighlight);
                    }
                    else
                    {
                        tex.SetPixel(x, y, fill);
                    }
                }
            }
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// Procedurally renders a crisp anti-aliased 5-pointed star texture:
        /// - Filled: vivid yellow star with bold black outline
        /// - Empty: subtle hollow outline star
        /// </summary>
        private static Texture2D CreateStarTexture(int size, bool filled, bool darkSkin)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            const float k1x = 0.809016994375f;
            const float k1y = -0.587785252292f;
            const float k2x = -k1x;
            const float k2y = k1y;
            const float r = 0.86f;
            const float rf = 0.45f;
            float bax = rf * (-k1y);
            float bay = rf * k1x - 1.0f;
            float baDot = bax * bax + bay * bay;

            float aa = 2.6f / size;
            float outlineWidth = filled ? 0.145f : 0.095f;

            Color blackOutline = new Color(0.06f, 0.06f, 0.07f, 1.0f);
            Color yellowTop = new Color(1.0f, 0.90f, 0.18f, 1.0f);
            Color yellowBottom = new Color(1.0f, 0.72f, 0.04f, 1.0f);
            Color emptyOutline = darkSkin
                ? new Color(0.58f, 0.60f, 0.65f, 0.85f)
                : new Color(0.38f, 0.40f, 0.45f, 0.85f);
            Color emptyInner = darkSkin
                ? new Color(0.10f, 0.10f, 0.12f, 0.18f)
                : new Color(0.20f, 0.22f, 0.26f, 0.10f);

            for (int py = 0; py < size; py++)
            {
                float ny = ((py + 0.5f) / size) * 2.0f - 1.0f; // -1 bottom, +1 top
                float gradT = Mathf.Clamp01((ny + 0.85f) / 1.7f);
                Color fillCol = Color.Lerp(yellowBottom, yellowTop, gradT);

                for (int px = 0; px < size; px++)
                {
                    float nx = ((px + 0.5f) / size) * 2.0f - 1.0f;

                    // Slight downward shift so star visually centers nicely
                    float x = Mathf.Abs(nx);
                    float y = ny + 0.04f;

                    float d1 = Mathf.Max(k1x * x + k1y * y, 0.0f);
                    x -= 2.0f * d1 * k1x;
                    y -= 2.0f * d1 * k1y;

                    float d2 = Mathf.Max(k2x * x + k2y * y, 0.0f);
                    x -= 2.0f * d2 * k2x;
                    y -= 2.0f * d2 * k2y;

                    x = Mathf.Abs(x);
                    y -= r;

                    float h = Mathf.Clamp((x * bax + y * bay) / baDot, 0.0f, r);
                    float dx = x - bax * h;
                    float dy = y - bay * h;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) * Mathf.Sign(y * bax - x * bay);

                    // dist < 0 inside star, dist > 0 outside star
                    if (filled)
                    {
                        float outerAlpha = 1.0f - SmoothStep(-aa, aa, dist);
                        if (outerAlpha <= 0.001f)
                        {
                            tex.SetPixel(px, py, Color.clear);
                        }
                        else
                        {
                            float innerMask = 1.0f - SmoothStep(-outlineWidth - aa, -outlineWidth + aa, dist);
                            Color col = Color.Lerp(blackOutline, fillCol, innerMask);
                            col.a = outerAlpha;
                            tex.SetPixel(px, py, col);
                        }
                    }
                    else
                    {
                        float outerAlpha = 1.0f - SmoothStep(-aa, aa, dist);
                        if (outerAlpha <= 0.001f)
                        {
                            tex.SetPixel(px, py, Color.clear);
                        }
                        else
                        {
                            float innerMask = 1.0f - SmoothStep(-outlineWidth - aa, -outlineWidth + aa, dist);
                            Color col = Color.Lerp(emptyOutline, emptyInner, innerMask);
                            col.a *= outerAlpha;
                            tex.SetPixel(px, py, col);
                        }
                    }
                }
            }

            tex.Apply();
            return tex;
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3.0f - 2.0f * t);
        }
    }
}

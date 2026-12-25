# LiteDesk 1.1 native themes

Ten distinct native palettes are selectable in Workbench → Settings → Appearance. Selection previews immediately and persists in the existing configuration store and backup/restore.

| Theme | Fence opacity |
|---|---:|
| 深海墨绿 | 100% |
| 晨雾浅色 | 100% |
| 星海蓝 | 100% |
| 松林绿玻璃 | 90% |
| 暖砂杏 | 100% |
| 暮紫 | 100% |
| 冰晶蓝玻璃 | 88% |
| 柔粉玻璃 | 91% |
| 烟灰玻璃 | 87% |
| 赤红机甲 | 94% |

Five tinted palettes use real Windows native layered-window opacity for desktop fences only, not a flat approximation or wallpaper screenshot. The dashboard and search stay opaque and use the corresponding palette. High-contrast text and light borders are shared by all windows. Win11 native rounded-corner preference is requested where supported; unsupported/layered combinations retain square corners, without a region mask.

No compositor plug-in, browser runtime, animation, wallpaper access or system settings changes. The benchmark's hidden fences remain hidden.

Synthetic QA: 69 real WinForms and persistence assertions (including Win32 layered-window alpha for all tinted palettes and all settings choices); 163 config checks and original offscreen fence/dashboard regressions (18 dashboard checks), native DPI reading 240 (250%). No personal desktop files or startup setting changed.
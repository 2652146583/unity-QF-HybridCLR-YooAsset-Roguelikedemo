纸箱涂鸦堡垒 — 正式美术素材交付
日期：2026-11-29

交付内容
6 张运行时贴图，合计 33 个可使用的 Unity Sprite。
角色、UI、特效为真正带 Alpha 的 PNG 图集，已经在 .meta 中写入 Multiple Sprite 切片、稳定名称与 ID。
战斗背景、加载背景为无透明通道 JPEG；标题为独立透明 PNG。
素材已通过 Unity MCP 接入竖屏 LaunchPanel，使用 QF Bind；详情见 LaunchPanel_Integration.txt。

目录与清单
Characters/characters.png：512×384，6 个精灵
  base_intact：正常电池纸箱基地，256×256
  base_damaged：受损／断电基地，256×256
  turret_head：蓝色卷笔刀炮头与红色蜡笔炮管，128×128，炮口向图像上方
  turret_mount：瓶盖炮塔底座，128×128
  enemy_paper_plane：纸飞机快敌，128×128
  enemy_eraser_tank：橡皮重装敌，128×128

UI/ui.png：512×512，16 个精灵
  button_primary / button_secondary：空白按钮
  panel_kraft / panel_paper：空白面板
  icon_health / icon_timer / icon_pause / icon_restart
  button_skill / icon_trophy / icon_defeat / icon_star
  progress_track / progress_fill / icon_flag / icon_sound
  按钮、面板及进度条底框已写入九宫格 Border。按钮文字应由 UGUI/TMP 单独叠加。
  所有图标通过切片复用同一张图集，避免额外复制出同内容的小贴图。

VFX/effects.png：512×256，8 个精灵
  projectile_crayon / muzzle_flash / hit_spark / aoe_paint_splat
  aoe_radius_ring / move_dust / win_confetti / explosion_paper
  用缩放、旋转、淡出和位移动画复用；这是静态特效元件，不是帧动画。

Environment/battlefield.jpg：512×912
  薄荷绿方格纸战场，中央留空，边缘为胶带、纸板和文具装饰。

Loading/loading_background.jpg：512×912
  中部为纸箱堡垒与角色插画，上部留标题空间，下部留加载状态与进度条空间。
Loading/title_logo.png：512×256
  独立透明中文标题“纸箱涂鸦堡垒”，可同时用于开始界面。
  加载进度条复用 UI 图集中的 progress_track 与 progress_fill。

加载页面拼装建议
使用竖屏 Canvas，例如参考分辨率 1080×1920；背景以 Cover 铺满并居中裁切。
优先将标题、插画主体和加载区放在安全区内；进度条下方留出系统手势条区域。
512×912 素材示例坐标（左上为原点）已用于预览：
  标题矩形：x=50, y=12, width=412, height=206
  状态文字：约 y=755，可用“正在整理小小堡垒…”
  进度条底框：x=66, y=788, width=380, height=38
  填充内框：x=77, y=799，满宽约 358，高 16；按实际底框边缘微调
  百分比：约 y=838
状态、百分比及动态提示由 TMP/UGUI 显示，使用包含所需中文字形的字体。
当前面板使用 Sliced 填充与 RectMask2D 裁切，保持固定形状，避免圆角随进度拉伸。
工程 Launcher 面板和 LaunchViewportScale 已改为 1080×1920 竖屏布局，并适配安全区。
Documentation/Editor/LaunchPanel_Unity_*.png 为真实运行截图，其余 Layout / Overview 仍是静态素材拼装预览。

Unity 使用说明
导入完成后展开 characters.png、ui.png、effects.png，可直接将命名子精灵拖入 SpriteRenderer 或 UGUI Image。
Sprite Pixels Per Unit=100；炮头使用自定义 Pivot=(0.5,0.35)，底座保持固定。
根据炮塔根节点放置炮头与底座，再围绕炮头 Pivot 旋转；预览展示了组合后的视觉关系。
空白按钮和面板使用 Image.Type.Sliced，图标与技能按钮使用 Simple 并保持比例。
碰撞形状请用简单 Circle/BoxCollider 手动配置；素材未生成自动物理轮廓。

低内存处理与估算
每张运行时贴图宽度最高 512；背景高度 912。透明图集按用途集中，基地为 256，其他角色为 128。
全部运行时 .meta 已关闭 Mip Maps、Read/Write、Streaming Mipmaps；采用 Bilinear、Clamp、无 NPOT 放大。
导入类型为 Sprite；大图生成原稿保留在 Codex 生成目录，未放入 Assets。
原生像素、Alpha、切片范围、九宫格边界和导入配置已通过离线检查，结果见 ValidationReport.json。

6 张运行时图片磁盘大小合计：1,073,033 bytes，约 1.02 MiB。
不启用 GPU 压缩、按 RGBA32、无 mipmap 的纹理像素数据估算：
  角色图集：0.75 MiB
  UI 图集：1.00 MiB
  特效图集：0.50 MiB
  战斗背景：1.78125 MiB
  加载背景：1.78125 MiB
  标题：0.50 MiB
  全部同时驻留：6.3125 MiB
  战斗仅加载角色、UI、特效、战斗背景：4.03125 MiB
  加载页仅加载背景、标题、UI：3.28125 MiB
以上为纹理像素数据估算，不包含引擎对象、驱动对齐、临时解码、图集重打包或其他游戏资源。
JPEG/PNG 文件压缩大小不代表运行时内存。平台格式保持自动选择，未强制假定所有小游戏设备都支持 ASTC。
已完成 Unity Editor 实际导入与 LaunchPanel 播放检查，尚未执行目标小游戏真机 Profiler 验证。
接入时加载页关闭后释放背景与标题的资源句柄；避免把本套图集再次打进额外 SpriteAtlas，形成重复纹理副本。
不要将 Art 根目录整包加载；按当前界面与战斗需要加载引用资源。

预览、提示词与可复现文件
Documentation/Editor/Loading_Layout.jpg：加载页素材拼装预览
Documentation/Editor/Battle_Layout.jpg：战斗素材拼装预览
Documentation/Editor/Loading_And_Battle.jpg：两张竖屏并排预览
Documentation/Editor/Asset_Overview.jpg：角色、UI、特效、标题总览
Editor 目录内预览不应参与运行时收集；旧 Art/Previews 也不要加入运行时资源包。
GenerationPrompts.json：本轮完整提示词，使用内置 image_gen，以所选纸箱方案为风格参考。
Sources.json：生成原稿的本机路径。
BuildArt.ps1：使用 System.Drawing 机械缩小、裁切选区、打包图集、转存格式及写入导入设置。
BuildPreviews.ps1：将正式素材按示例坐标拼成静态预览。
AssetManifest.json：尺寸、磁盘大小、RGBA32 估算和命名切片坐标。JSON 使用左上原点，Unity .meta 已换算为左下原点。

大致投入时间
未超出题目建议预算。本轮以静态小图集和变换动画元件控制资源量，未制作逐帧角色动画。

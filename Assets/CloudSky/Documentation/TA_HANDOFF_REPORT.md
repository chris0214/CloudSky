# CloudSky 技术美术（TA）工程架构与续写交接报告

> **版本状态**：`CloudSky v1.0.1 Release`（2026-11-28 专业审查加固版）  
> **基线环境**：Unity `2022.3.22f1` · Built-in Render Pipeline (BIRP) · Linear Color Space · Direct3D 11 (`SM 5.0`)  
> **核心红线**：**VRChat 世界运行时严格零 C# 脚本**（`Assets/` 下非 `Editor/` 目录的 `.cs` 文件数必须恒等于 `0`）

---

## 1. 新接手 TA 5 分钟启动清单（零踩坑必读）

1. **打开工程**  
   使用 Unity Hub（版本 `2022.3.22f1`）打开工程根目录，双击 `Assets/CloudSky/Scenes/CloudSky Demo.unity`，从顶部菜单打开 **`Tools -> CloudSky -> CloudSky Studio`** 即可进入实时体积云与物理光谱大气编辑态。
2. **第一条铁律：保护热态 `Library/ShaderCache`（避免 20 分钟冷编译）**  
   - `CloudSky.shader` 与 `CloudSkyDepthComposite.shader` 包含完整的三维体积光线步进、多重散射、高云、极光、星空与冰晶光学逻辑。在 Windows D3D11 `fxc` 下，首次冷编译全部变体约需 **15~20 分钟**；而热缓存（Warm ShaderCache）下打开工程或批处理验证仅需 **10~12 秒**！
   - **操作守则**：
     - 只改编辑器 UI、预设或材质同步逻辑时，**切勿触碰 `.shader` 或 `Includes/*.cginc`**（哪怕加一个空格注释也会使对应 Shader 哈希失效重编）。
     - 若确实需要修改 Shader 算法，一次性合并完所有 HLSL 改动再统一触发编译（尤其注意 D3D11 `fxc` 严禁在动态条件分支内调用 `fwidth/ddx/ddy`，也避免在复杂循环 `if/else` 内调用带提前 `return` 且含 `out` 参数的函数）。
3. **第二条铁律：D3D11 `ps_5_0` 16 采样器硬件上限（当前实占 `11 / 16`，余量 5 槽）**  
   - PC VRChat (D3D11 SM 5.0) 单 Pass 像素着色器最多允许绑定 **16 个 `SamplerState`**（`s0 ~ s15`）。
   - `v1.0.1` 已将全部天空 LUT、`_AuroraRampTex`、`_MoonAlbedoTex` 统一收拢至单个共享 `cloudSky_Linear_Clamp_sampler`，并将 `_RealStarData` 切换为 `Texture2D.Load()`（0 采样器占用），**最重全特性变体仅占 `11 / 16` 个采样器**。新增任何贴图槽位时，必须继续复用 `cloudSky_Linear_Clamp_sampler` / `nnk_Linear_Repeat_sampler` 或 `.Load()`，严禁随意用 `sampler2D` 隐式新建独立采样器！
4. **第三条铁律：批处理命令行进程安全**  
   - 若通过命令行调用 `Unity.exe -batchmode -quit` 做自动化回归截图，执行前务必先检查 `Temp/UnityLockfile` 是否存在；清理卡死进程时必须按命令行过滤 `CommandLine -like "*VolumeCloudSystem*"`，严禁全局强杀其它正在打开的 Unity 实例。

---

## 2. 工程目录与核心文件职责地图

```text
Assets/CloudSky/
├── Shaders/                                # 核心渲染与 GPU 计算着色器（运行时纯材质驱动）
│   ├── CloudSky.shader                     # 主天空盒着色器（CloudSky/BIRP/Physical Sky）
│   ├── CloudSkyDepthComposite.shader       # 场景 3D 深度遮挡合成体（修复高空俯瞰地面挡云）
│   ├── CloudSkyWeatherVolume.shader        # 低空指数高度雾 / 山谷云海雾 / 屏幕空间落雷照地 / 远山瑞利透视
│   ├── SpectralTransmittance.shader        # 预积分 4 波段光谱大气透射率 LUT 生成器 (256×64)
│   ├── SpectralMultiScattering.shader      # 预积分 4 波段各向同性多重散射 LUT 生成器 (32×32)
│   ├── CloudSkySkyView.shader              # 球面非均匀地平线加密 SkyView LUT 生成器 (192×108)
│   ├── CloudSkyBaked.shader                # 静态 6 面体线性 HDR Cubemap 显示着色器
│   ├── CloudSkyEditorTacticalMap.shader    # 全屏 M 键「天穹战术气象大地图」实时卫星云海与地形蓝图着色器
│   ├── NNKCloudNoiseGen.compute            # 纯数学 GPU 分片烘焙器（生成 256³/512³ 体积云噪声）
│   └── Includes/
│       ├── SpectralAtmosphere.cginc        # 4 波段连续光谱物理大气核心（CIE 1931 正交求积 + 太阳软半影）
│       ├── CloudSkyAtmosphere.cginc        # 大气调度、太阳临边昏暗与蒙气差扁日折射、SkyView 查表
│       ├── CloudSkyUdsClouds.cginc         # 三维体积主云、双引擎复合、五组件砧状积雨云、hp_phi_fwd 多重散射
│       ├── CloudSkyHighClouds.cginc        # 真 3D 钩卷云、五维高积云、波状高层云、82km 夜光云、9.5km 航迹云
│       ├── CloudSkyStormLightning.cginc    # 18km 扇区确定性云内体积闪电、分叉主闪电弧与远景倾斜雨幡
│       ├── CloudSkyNight.cginc             # 月相球面受光、HYG 真实星表 + 地平线色散闪烁、双银河、流星雨、极光
│       └── CloudSkyOptics.cginc            # 双彩虹（主虹/副霓）、彩边衍射月华、22° 冰晶日/月晕与稀有日弧
├── Editor/                                 # 纯编辑器工作台、管线同步与自动化验证（不进运行时包）
│   ├── CloudSkyAuthoringWindow.cs          # CloudSky Studio 主工作台（圆角自适应双列、6 预设、常用/专家分层）
│   ├── NNKCloudGuiStyle.cs                 # CloudSkyLoc 三语词库 (中/日/EN) + 硬件抗锯齿圆角 UI 主题系统
│   ├── CloudSkyMaterialEditor.cs           # Skybox 材质自定义 ShaderGUI 面板
│   ├── CloudSkyProfile.cs                  # 天空权威序列化数据资产 (ScriptableObject) 与材质属性映射
│   ├── CloudSkyUdsClouds.cs                # 三维云参数结构、0~10 六联动曲线解算与天气预设参数表
│   ├── CloudSkyPreviewRenderer.cs          # 无损实时预览渲染器与光谱 LUT 缓存管理
│   ├── CloudSkyBuilder.cs                  # VRChat 零脚本材质固化器、LUT 重建与纯净白名单 .unitypackage 导出
│   ├── CloudSkyDepthVolumeSync.cs          # CloudSky Depth Volume 自动装配与材质参数实时镜像同步
│   ├── CloudSkyWeatherVolumeSync.cs        # CloudSky Atmospheric Volume 自动装配、按需启停与参数同步
│   ├── CloudSkyTacticalMapWindow.cs        # 游戏级 M 键「天穹战术气象大地图」（滚轮缩放 / 地形轮廓 / 连笔绘云 / 双击看云）
│   ├── NNKCloudTextureBakerWindow.cs       # GPU 3D/2D 噪声烘焙工坊 + 5 档纵向剖面曲线台 + 卫星云图小地图画板
│   ├── CloudSkyCubemapBaker.cs             # 6 面体线性 HDR Cubemap 离线烘焙器
│   └── CloudSkyHandoffEntry.cs             # 自动化回归测试、多机位截图对比与一键验证入口
├── Generated/                              # 100% 程序化生成的体积纹理与星表资产
│   ├── NNKCloud/                           # FormationVolume (256²×128), 3DCells (256³), ScShape (128³), ProfileLUT 等
│   └── RealSky/                            # HYG v4.4 真实恒星空间编码纹理
├── Textures/Celestial/                     # 公有领域 / 开源许可天体贴图（LRO 月面、NASA SVS 2020 HDR 银河、ESO 银河）
├── Profiles/NNKCloud/                      # 默认 Studio 配置与固化后的 VRChat 零脚本持久化材质集
├── Scenes/CloudSky Demo.unity              # 零脚本标准演示场景
└── Documentation/                          # 用户使用说明、TA 交接报告与第三方开源许可声明
```

---

## 3. 核心算法与渲染架构详解

### 3.1 物理光谱大气管线（`SpectralAtmosphere.cginc` · `AtmosphereRevision = 5`）
不同于传统游戏天空在固定单波长（如 `680 / 550 / 440 nm`）采样的 RGB 近似，本系统在 `380 ~ 725 nm` 可见光域采用 **CIE 1931 2° 标准观察者色匹配函数连续预积分 4 波段光谱基**：
- **波段划分**：Band 0 `[608..725 nm]`（深红-橙红）、Band 1 `[534..608 nm]`（黄绿-琥珀）、Band 2 `[478..534 nm]`（青绿-天青）、Band 3 `[380..478 nm]`（深蓝-靛蓝）。
- **核心优势**：彻底根除了传统离散 `430 nm` 单点采样在转换线性 sRGB 时产生的负绿通道截断（即晚霞和蓝调时刻天幕发紫/品红伪影的问题），经 `5 nm` 69 波段真值基准检验，地平线金霞色度误差降低 `9.8×`，臭氧蓝调色度误差降低 `3.4×`。
- **关键物理特性**：
  1. **Bucholtz (1995) 瑞利散射 + King 分子各向异性去极化因子（`0.0279`）**；
  2. **Serdyuchenko / Gorshelev 臭氧 Chappuis 吸收带** + 平流层 `25 km` 臭氧峰值高度混合加密步进（`t = L * (0.38u + 0.62u²)`），避免暮光步进跨过臭氧层；
  3. **参数化气溶胶高度标高（`AerosolScaleHeightKm`）与单次散射反照率（`AerosolSingleScatteringAlbedo`）** + HG-Draine 双瓣气溶胶相函数；
  4. **`±0.266°` 太阳视圆盘地球阴影软半影求积（`CSSpectralLookupSolarTransmittance`）**：在透射率 LUT 上做上下日轮边缘三点高斯求积，消除日落后地平线生硬的地球阴影亮暗断层；
  5. **太阳光球物理光学（`CSEvaluatePhysicalSolarDisk`）**：包含 Neckel & Labs (1994) 四波段波长相关临边昏暗（日心亮白、日缘暖金）、沿日盘垂直高度的逐像素差异大气消光（落日上半盘金黄、下半盘绯红）以及 Sæmundsson (1986) 大气蒙气差折射导致的近地平线约 `16.8%` 椭球扁日效应。

### 3.2 三维体积云造型与多重散射管线（`CloudSkyUdsClouds.cginc`）
1. **0 → 10 智能六联动单滑杆**：
   在 `CloudSkyUdsSettings` 中，单个 `CloudCoverage (0~10)` 同时联动：内部基础密度、低云量零推清空（`CloudCoverage = 0` 时绝对无残云）、双向晴空走廊 `MacroVariation` 权重、以及高云量（`>6.6`）时的无缝阴天简化融合 `Simplified`，保证从晴空、疏云、积云海到满天阴云全程无撕裂。
2. **双通道减法雕刻与柔透团块控制**：
   - 宏观骨架由 `FormationVolume`（流场扭曲 Perlin + 高度起伏）结合 `64×256 CloudProfileLUT`（纵向宽度 `R`、内部消光基底 `G³`、平底雕刻保护 `B`）生成；
   - 中高频细节由 `3DCells`（宽带粉红 Worley FBM + 3D Curl 丝絮）执行保零平滑幂函数表皮收缩与 `3.5x` 双层域扭曲花菜内凹雕刻；
   - 支持双造型引擎切换与混合（`MainCloudMode`：标准立体积云 / `50km` 四层气象图 + `6km` 气团体积 / 复合双层云系）。
3. **单一物理守恒多重散射核心（`hp_phi_fwd`）**：
   实时预览、VRChat 固化材质与离线 6 面体 HDR 烘焙 **100% 共享同一套光照方程**（单一等比锥形向阳步进 + 无逃逸吸收 `T_abs` + 对称中心差分宏观法线 `C_top` + Hillaire 三八度前/后向相位 + 云腹天青漫射底托 `SkyBlueShadowTint`），彻底消除了早期双模型切换导致的黑边叠乘或预览/烘焙不一致问题。

### 3.3 VRChat 零脚本三层场景协作机制（重点维护逻辑）
由于 VRChat 世界禁止上传自定义 C# 脚本，系统在编辑器发布阶段通过 **三个纯材质球 + 静态网格壳体** 实现完整的三维空间交互：

| 层级 | 场景对象 / 资产输出位置 | 着色器与渲染队列 | 解决的核心问题 |
| :--- | :--- | :--- | :--- |
| **1. 天空背景层** | `RenderSettings.skybox`<br>（用户场景发布至 `Assets/CloudSkyPublished/<场景名>/<场景名>_Sky.mat`） | `CloudSky/BIRP/Physical Sky and Volumetric Clouds`<br>(`Background`) | 渲染物理光谱大气、日月星辰银河极光、以及背景天空中的高云与三维主云；支持任意负海拔（`y <= 0` 地下室/海滩/盆地）真实三维视差，并在浓云不透明像素自动早退跳过背后极光/星表/银河/流星计算 |
| **2. 深度遮挡层** | 场景对象 `CloudSky Depth Volume`<br>（配对 `<场景名>_DepthComposite.mat`，预览态使用 `DontSave` 临时对象零残留） | `CloudSky/BIRP/Scene Cloud Depth Composite`<br>(`Transparent-100`, `Cull Front`, `ZTest Always` + 零片元裁剪 `ShadowCaster`) | 采样 `_CameraDepthTexture` 反算三维世界距离（自带零开销裁剪 `ShadowCaster` 自动激活 VRChat BIRP 深度缓冲）：高空俯瞰云海正确遮盖远山，近处建筑正确遮挡背景云 |
| **3. 低空体积与照地层** | 场景对象 `CloudSky Weather Volume`<br>（配对 `<场景名>_WeatherVolume.mat`，`ShadowCastingMode.Off`） | `CloudSky/BIRP/World Space 3D Weather Volume`<br>(`Transparent+60`, `Cull Front`, `ZTest Always`) | 承接：① 三维风移指数高度雾与山谷翻涌云海雾；② 深度重建屏幕空间 3D 表面位置与法线实现落雷照地；③ 晴空远山 4 波段瑞利/气溶胶空气透视。自带 VR 镜子与未绑定深度图安全早退；无雾/无闪电时自动关闭 `MeshRenderer`（`0 DrawCall`） |

---

## 4. 如何安全扩展 `CloudSky`（标准开发 SOP）

### 4.1 在面板中新增一个材质参数的标准 4 步
1. **着色器属性复用优先**：检查 `CloudSky.shader`（及需要同步的 `CloudSkyDepthComposite.shader` / `CloudSkyWeatherVolume.shader`）中是否已有空闲 `Vector` 分量（例如 `.w` 未用通道），优先打包进现有 `Vector4` `CBUFFER` 属性，避免增加独立属性与采样器。
2. **数据层映射**：在 `Assets/CloudSky/Editor/CloudSkyProfile.cs` 中添加带默认值与 `[Range]` 的字段，并在 `CreateFromMaterial`（读取）与 `ApplyTo`（写入材质）中双向同步；若该参数影响 `Depth Composite` 或 `Weather Volume`，把属性名加入 `CloudSkyDepthVolumeSync.SyncedFloatProps/SyncedVectorProps` 或 `CloudSkyWeatherVolumeSync` 的同步数组。
3. **三语 UI 暴露**：在 `Assets/CloudSky/Editor/CloudSkyAuthoringWindow.cs` 对应分类卡片中调用 `PropertyWithReset("FieldName", CloudSkyLoc.Tr("中文名", "日本語名", "English Name"), defaultVal)`；日常高频参数放外层，底层数学微调参数包裹在 `if (ExpertMode)` 内。
4. **运行一键回归验证**：关闭交互式编辑器后执行：
   ```powershell
   M:\UnityHub\ins\2022.3.22f1\Editor\Unity.exe -batchmode -quit -projectPath "M:\VrchatShader\VolumeCloudSystem" -executeMethod CloudSky.Editor.CloudSkyHandoffEntry.VerifyStudioGuiAndCorePresets -logFile "Logs\Verify.log"
   ```
   确认 `ExitCode = 0`、`NonEditorCS = 0` 且 `Logs/StudioCorePresets_Verify/` 下 6 张基准图色彩与亮度正常。

### 4.2 后续独立包续写规范：`CloudRain` 与 `CloudSnow`
根据三包物理隔离架构（详见根目录 `HANDOFF_2026-11-27_CLOUDSKY_AND_WEATHER_SPLIT.md`）：
- **`Assets/CloudSky/` 已封版定型**：开发近景降雨（`Assets/CloudRain/`）与近景降雪（`Assets/CloudSnow/`）时，**严禁在代码层面 `using CloudSky` 或修改 `CloudSky` 内的任何文件**，确保三个包可各自独立导出 `.unitypackage` 互不报错。
- **跨包弱耦合联动**：若 `CloudRain` / `CloudSnow` 编辑器面板需要“一键对齐当前天空风向与天光”，仅在各自 `Editor` 脚本中读取 `RenderSettings.skybox`（通过 `skybox.HasProperty("_Wind")` 读取风向向量）与 `RenderSettings.sun`，将数值静态写入雨雪粒子与地面水洼/积雪材质球即可，运行时依旧保持 100% 零脚本。

---

## 5. 关键自动化检查命令速查

| 检查目标 | `-executeMethod` 入口方法 | 说明 |
| :--- | :--- | :--- |
| **GUI、三语、6 预设实拍与纯净包导出** | `CloudSky.Editor.CloudSkyHandoffEntry.VerifyStudioGuiAndCorePresets` | 检查非 Editor 脚本数 = 0、验证三语与窗口生命周期、渲染 6 张核心预设图并导出 `Releases/CloudSky-BIRP-PC.unitypackage` |
| **纯天空与零脚本场景收尾验证** | `CloudSky.Editor.CloudSkyHandoffEntry.VerifyCloudSkyCleanClosure` | 检查全部 5 个着色器 0 报错、场景 0 MonoBehaviour、重烘焙默认 VRChat 材质并实拍 3 张 1080p 验收图 |
| **物理光谱大气 6 镜头对比实拍** | `CloudSky.Editor.CloudSkyHandoffEntry.CapturePhysicalAtmosphereAfter` | 渲染正午日轮、黄金落日扁日、维纳斯带、火烧晚霞、远山空气透视与 24h 动态太阳 6 组 1080p 测试图 |
| **工作台生命周期与 HDR 烘焙严苛单测** | `CloudSky.Editor.CloudSkyAuthoringValidation.Run` | 验证多场景切换恢复、太阳替换保护、时钟独立性、SkyView 查表像素误差与 6 面体 HDR 烘焙回读一致性 |

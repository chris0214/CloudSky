# 物理天空与体积云参考

核对日期：2026-11-09。下面区分公开算法、独立渲染演示和 Unity 接入参考。
它们均不能仅凭仓库说明视为已通过 VRChat 客户端适配。

## Nubis 原始资料

### Nubis Evolved, 2022

https://advances.realtimerendering.com/s2022/index.html

页面中的 Nubis Evolved: Real-Time Volumetric Clouds 节包含 Andrew Schneider 的原始讲座。
重点是云区覆盖与高度轮廓、团状和丝状三维噪声侵蚀，以及不同距离和场景类型的渲染取舍。
本项目参考其云形分工、近远采样和早停思路。

远景方案包含时域重建，不能把讲座中的性能直接用于本项目。

无视频版原始 PDF：

https://advances.realtimerendering.com/s2022/SIGGRAPH2022-Advances-NubisEvolved-NoVideos.pdf

### Nubis Cubed, 2023

https://advances.realtimerendering.com/s2023/index.html

作者的公开 PDF：

https://d3d3g8mu99pzk9.cloudfront.net/AndrewSchneider/Nubis%20Cubed.pdf

全三维体素云、压缩距离场跳空、细节升频和预计算光照网格是重要差异。
第 19-27 页回顾 2022 的云形；第 126 页展示近处实时太阳采样加光照网格；
第 139 页讨论用轮廓、视角和云内深度表现内部柔亮。

本项目采用可离线生成的周期噪声、天气上界、细节层级和光学厚度代理。
完整距离场与光照网格需要专用资产、更新路径和验证，未在本版实现。
讲座及公开资产仍受各自声明约束，公开讲座不是随意复制游戏源码的许可。

2026-11-09 用户反馈修正中再次核对原始 PDF：

- 2022 PDF 第 20–39 页：覆盖、云底和云顶轮廓、局部高度与三维噪声的分工。
- 2023 PDF 第 19、25–26 页：高度轮廓乘覆盖率得到空间包络，
  再由三维噪声侵蚀成连续密度。避免在过早的平滑阈值中把天气柱压成实心。
- 2023 PDF 第 97–109 页：圆瓣与纤丝的不同噪声职责。PDF 页序与页内印刷页码有差异。

本次暴露独立的云顶发展、平云底、圆瓣、纤丝、竖向拉伸、扰动、底顶过渡、
区域高度差异，以及高云的尺度和方向。塔状积云和积雨云另用有限椭球云团与宽扁云帽
控制大形，再做三维侵蚀。这是本项目的简化包络，不是 Nubis³ 的体素资产与升频算法。
高耸云整颗读取本格中心天气，避免二维天气图把云体和云帽切碎；
原天气 A 的局部上界不再适用，所以这两种模式停用该空区跳步。其余模型沿用原上界。
这两种形态在面板标为试验，分布与细节过渡仍需以画面对照深化。
未实现 Alligator、Curly-Alligator、NVDF、完整体素光照或 UDS 的节点与贴图。

## 天空大气

### Blender / Spectral Multiple-Scattering Sky

https://fgarlin.com/blog/spectral-sky/

固定源码：

https://github.com/blender/blender/blob/a61c7412cfffed04db4504ca9c3aaaf585f02ae8/intern/sky/source/sky_multiple_scattering.cpp

Blender 手册：

https://docs.blender.org/manual/en/latest/render/shader_nodes/textures/sky.html

本次按用户反馈接入该公开 MIT 模型的四波长大气系数、光谱到 XYZ 拟合和高阶散射近似，
与原有 RGB 模型并列可选。天空、云的太阳透射和云前空气透视使用同一模型。
透射表保留四通道，alpha 是第四波长；不是透明度。

适配使用线性 sRGB、单位太阳白点归一、近地加密的高度查表与平方分布积分。
地球遮挡在查表前精确判定；若纹理过滤会混入被地球遮住的格子，则直接积分，
避免把地平线附近本来可见的太阳额外压暗。无空气和气溶胶时不添加地面间接天光。
这不等于复现 Blender 的色彩管理、完整光谱求解或太阳光度标定。
独立数值检查和 GPU 边界检查是不同证据，不能互相代替。

完整许可与 SHA256 见 [SpectralAtmosphere.NOTICE](../ThirdParty/SpectralAtmosphere.NOTICE.md)。

### Hillaire / A Scalable and Production Ready Sky and Atmosphere

https://github.com/sebh/UnrealEngineSkyAtmosphere

原作者随 EGSR 2020 论文发布的独立演示，MIT 许可。
透射率、多次散射和天空视图的预计算组织适合降低每帧成本。
它是天空与大气参考，不含完整体积云，也不是 Unity 包。

CloudSky 原有 RGB 模型使用独立编写的球面输运积分和较低方向数的各向同性高阶散射近似；
没有直接复制该仓库代码或宣称数值完全一致。

### Bruneton / Precomputed Atmospheric Scattering

https://github.com/ebruneton/precomputed_atmospheric_scattering

交互演示：

https://ebruneton.github.io/precomputed_atmospheric_scattering/demo.html

BSD-3-Clause 许可。完整多次大气散射与预计算方法的经典参考；
其预计算资源和查询函数需整体集成，单独一小段天空函数不足以复现。
不包含云。

用户补充的逐函数说明：

https://ebruneton.github.io/precomputed_atmospheric_scattering/atmosphere/functions.glsl.html

这里值得参考的是有限距离透射、散射和预乘合成之间的关系。
原 RGB 路径使用较小的透射/多散射/SkyView 纹理，加四段相机到代表云距离的积分；
光谱路径使用四波长透射表、天空表和八段相机到代表云距离积分。
没有把 Bruneton 的多阶预计算与高维散射纹理完整移入 Unity。

## 用户提供的云形参考

本次阅读了用户提供的 11 份文章归档，重点按以下分工使用：

- 聆枫 LingFeng 的《UE5 TA 体积云材质为什么是一大堆 Remap》：
  覆盖率阈值后的归一化、天气大形与高度剖面分工。
  https://zhuanlan.zhihu.com/p/6243450539
- 得了的《Nubis 体积云在 UE5 中的实现（美术向）》：
  云种、高度轮廓、低频云瓣和高频边缘的不同职责。
  https://zhuanlan.zhihu.com/p/2048360665094547291
- Ayanami 的《unity 天空之体积云（ue_密度函数）（中）》及上、下篇：
  二维分布和轮廓决定包络，再由三维主形与较细噪声雕刻；
  云的代表距离用于空气透视。其 UDS 分析属于二手观察，不是插件完整源码。
  https://zhuanlan.zhihu.com/p/1895043600208880573
- 地平线云景实现、HDRP 迁移和风格化体积云文章：
  用于检查主形、采样成本和远距离侵蚀，未据其中的性能数字推导本项目帧率。
- 各向同性多重散射近似、大气散射实战与 UE 大气文章：
  用于区分云内柔亮补光、空气散射和天空预计算的职责。

早期原有云形修改为：归一化天气覆盖率 → 覆盖率/高度轮廓图 → 三维云瓣雕刻 →
中尺度起伏和细边缘 → 密度；天气 B 参与每柱厚度，顶部允许随风偏移。
通过同镜头尺寸/覆盖率对照，选择 3200 米主形与 14000 米天气周期；
太阳射线改用靠近表面的密集采样，视线改用近密远疏的指数距离分段。

Ultra Dynamic Sky 的截图是美术目标。没有复制它的节点图、贴图或插件代码，
也没有运行原插件作等价性验证。参考文章里的 Remap 混合式可保持数值范围，
但不能保证直方图或实际云覆盖率保持不变，本项目不把它当成这一性质的证明。

反馈中的交互跳变已经定位到旧预览：交互时视线 192→48、太阳遮光 12→4、
大气 40→12；主云纹理的细节层级又包含积分步长，因而切换质量会改变被采样的密度场。
现改为交互与定格固定同样质量；纹理过滤按屏幕足迹与纹素尺度计算，
不再由积分步长决定美术细节。播放动画时画面随时间变化仍是预期行为。

## 同时包含天空和云

### elliahu / atmosphere

https://github.com/elliahu/atmosphere

当前仓库为 C++ / Vulkan / Slang，GPL-3.0。
包含大气、体积云、空中透视与光束，可直接看完整组合效果与架构。
它不是 Unity 插件，许可也不能按 MIT 处理。
作者给出的 GPU 性能只适用于其说明的测试环境。

### EmmyVoita / RealTimeAtmosphereRendering

https://github.com/EmmyVoita/RealTimeAtmosphereRendering

README 明确为 Unity Built-in 管线里的物理大气与云；
包含视频、开发记录及完整工程入口，接入方向与本项目最接近。
核对时未发现明确 LICENSE，因此本项目只将其作为效果和路线参考，
不复制或再分发其实现。

## Unity 云渲染补充

### yangrc1234 / VolumeCloud

https://github.com/yangrc1234/VolumeCloud

MIT，许可证文件为 LICENSE.md。
BIRP 云形、低分辨率绘制与时间重建值得参考。
作者明确标注停止维护，附带的大气系统也被标为未优化；
不能将其作为“完整高性能天空”的保证。
普通相机后处理接法仍需针对 VRChat 的相机权限重做。

## 本版选择

采用材质中的天空背景渲染，默认天空查表，云在三维密度中逐步采样。
这样不依赖主相机后处理、运行时 Compute Shader、历史帧纹理或自定义 MonoBehaviour。

多视角兼容、可移植性和资源自足是当前优先项。
天空查表的太阳高度限制、云内部光照与代表距离空气透视近似、缺少物体空中透视、
以及真实 VRChat 帧率均应分别看待，不能用“物理”一词掩盖边界。

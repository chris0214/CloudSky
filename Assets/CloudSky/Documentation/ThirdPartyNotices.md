# 来源与署名

CloudSky 的云 Shader、编辑器工具和生成纹理由本项目独立编写；
可选光谱大气由下述 Blender MIT 源码改编。数学模型与渲染设计参考以下公开资料：

- Fernando Garcia Linan / Blender Authors，光谱多重散射天空：
  https://github.com/blender/blender/blob/a61c7412cfffed04db4504ca9c3aaaf585f02ae8/intern/sky/source/sky_multiple_scattering.cpp
  改编范围为四波长大气系数、颜色转换拟合、相位函数和高阶散射近似。
  完整 MIT 许可、固定版本、源文件 SHA256 和适配差异见
  [SpectralAtmosphere.NOTICE](../ThirdParty/SpectralAtmosphere.NOTICE.md)。

- HanPi Volume Cloud / AshenOneArt：
  https://github.com/AshenOneArt/HPVolumeCloud
  参考其云形分工、边缘侵蚀和厚云内部柔亮的设计。
  原项目许可证附在 `HPVolumeCloud-LICENSE.txt`，便于保留来源和署名。
- Andrew Schneider / Guerrilla, Nubis Evolved (2022) and Nubis Cubed (2023)：
  https://advances.realtimerendering.com/s2022/index.html
  https://advances.realtimerendering.com/s2023/index.html
- Sebastien Hillaire, A Scalable and Production Ready Sky and Atmosphere Rendering Technique (2020)：
  https://github.com/sebh/UnrealEngineSkyAtmosphere
- Eric Bruneton, Precomputed Atmospheric Scattering：
  https://github.com/ebruneton/precomputed_atmospheric_scattering

用户提供的文章归档用于分析与美术比较，文章作者及原链接见 `Research.md`。
Ultra Dynamic Sky 是用户指定的美术参考。本包没有包含其插件代码、节点截图或贴图资产。

原论文、讲座、游戏资产与参考仓库保留各自版权和许可。
本包没有打包 Unity HDRP 源码或 Nubis 的体素资产。
Unity 编辑器、内置 include 与 VRChat SDK 分别适用其自身条款。

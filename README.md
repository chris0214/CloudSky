# CloudSky v1.0.2

**[v1.0.2 · 天空与场景天气联动](https://github.com/chris0214/CloudSky/releases/tag/v1.0.2)**

在 CloudSky Studio 的「环境联动」中检查当前场景。选择雨雪控制器和需要联动的材质后，点击「一键关联当前场景」。

雨量与雪量可以分别调整。新增可选的云层采样上限，默认关闭。

由龙娘ChatGPT6.3Astra 协助DEBUG~爱你喵

本项目全部代码、着色器、编辑器工具与程序化体积云噪声采用 **MIT License**（见 [Assets/CloudSky/LICENSE.txt](Assets/CloudSky/LICENSE.txt)）。

随包附带的真实观测天体数据遵循各自上游开源/公共领域协议（详见 [Assets/CloudSky/Documentation/ThirdPartyNotices.md](Assets/CloudSky/Documentation/ThirdPartyNotices.md)）：`HYG v4.4` 恒星目录衍生数据遵循 `CC BY-SA 4.0`，`ESO` 银河全景图遵循 `CC BY 4.0`，`NASA SVS 2020` 银河与 `LRO` 月面图属于公共领域（Public Domain）。

快速使用教程：
1. 从上方发布页下载 `CloudSky-BIRP-PC.unitypackage` 并导入 Unity `2022.3.22f1` 工程，双击打开 `Assets/CloudSky/Scenes/CloudSky Demo.unity`。
2. 点击顶部菜单 **`Tools -> CloudSky -> CloudSky Studio`**。
3. 在圆角工作台中一键切换 **中 / 日 / EN** 语言与 **6 套常用天气预设**（晴朗蓝天 / 晴空积云 / 绯红晚霞 / 清澈蓝调 / 阴雨雷暴 / 寒冬雪云），点击右下角 **`[一键发布 VRChat 天空材质]`** 即可按场景独立输出至 `Assets/CloudSkyPublished/<场景名>/`，固化为 100% 零运行时脚本的 VRChat 天空材质。




设计灵感与算法参考文献（Credits & Technical References）

CloudSky 的工作流设计、三维云形架构与物理天穹算法汲取了业界成熟天空插件的优秀设计灵感与现代实时渲染学术论文。**本项目全部 HLSL/Compute 着色器、编辑器工具与程序化体积纹理均为独立净室编写（Clean-Room Implementation），不包含任何商业插件的源码、材质节点或贴图资产。**

 1. 核心架构与交互设计灵感
- **Ultra Dynamic Sky (Everett Gunther)** —— 灵感参考：`0 ~ 10` 单滑杆多参数联动云量曲线、支持原地生长演化的 `FormationVolume` + 纵向三通道 `CloudProfile LUT` + 纯减法花菜边缘侵蚀体系、俯视手绘云图（Cloud Paint）以及简洁直观的分段式控制面板设计。
- **Sky Creator ( Dmitry Karpukhin )** —— 灵感参考：层云 / 层积云 / 积云多层解析高度包络与级联 `Remap` 气团造型思路，以及超级单体砧状积雨云（中段收腰上升塔柱 + 对流层顶铁砧铺展 + 风切变倾斜）的空间结构设计；本项目支持将两种云形引擎独立切换或混合叠加。
- **HPVolumeCloud (AshenOneArt, MIT)** —— 光照参考：基于水滴扩散格林函数的前向散射积分（`hp_phi_fwd`）与云冠宏观法线置信度，消除厚积云内部发黑与边缘黑描边问题。

2. 物理光谱大气与多重散射论文
- **Sébastien Hillaire (EGSR 2020)**, *A Scalable and Production Ready Sky and Atmosphere Rendering Technique* —— 64 方向斐波那契各向同性无限阶多重散射 LUT 与地平线加密 Sky-View 参数化。
- **Eric Bruneton & Fabrice Neyret (EGSR 2008)**, *Precomputed Atmospheric Scattering* —— 地平线感知的非线性大气透射率 LUT 映射。
- **Bucholtz (1995) / Serdyuchenko et al. (2014) / Fernando García Liñán (Blender Spectral Sky, MIT)** —— 结合 CIE 1931 2° × ASTM G-173 连续四波段光谱正交求积，精确还原瑞利分子散射（含 King 去极化因子）与平流层 25 km 臭氧 Chappuis 吸收带的清澈「蓝调时刻（Blue Hour）」。
- **Johannes Jendersie & Eugene d'Eon (SIGGRAPH 2023)**, *An Approximate Mie Scattering Function for Fog and Cloud Rendering* —— HG-Draine 双瓣气溶胶米氏散射相函数。

3. 三维体积云噪声、步进与传输论文
- **Andrew Schneider / Guerrilla Games (SIGGRAPH 2015 / 2022 / 2023)**, *Horizon: Zero Dawn / Nubis Evolved / Nubis Cubed* —— Perlin-Worley 多频团块雕刻、Curly-Alligator 交叉卷云丝缕以及两级粗细自适应步进 + 4 步二分云面锁定。
- **Robert Bridson et al. (SIGGRAPH 2007)**, *Curl-Noise for Procedural Fluid Flow* —— 周期性三维无散度旋度流体扭曲场。
- **Sébastien Hillaire (SIGGRAPH 2016)**, *Physically Based Sky, Atmosphere and Cloud Rendering in Frostbite* —— 多八度前/后向双瓣相位与消光衰减级数。
- **J. H. Joseph, W. J. Wiscombe & J. A. Weinman (JAS 1976)**, *The Delta-Eddington Approximation for Radiative Flux Transfer* —— 水滴强前向衍射尖峰分离与晚霞薄云镶金边透光近似。

4. 日月星辰、大气光学奇观与相机感知论文
- **Heinz Neckel & Dietrich Labs (Solar Physics 1994)** & **Þorsteinn Sæmundsson (1986)** —— 波长相关太阳光球临边昏暗与近地平线大气蒙气差「落日扁日」折射。
- **Henrik Wann Jensen et al. (SIGGRAPH 2001)**, *A Physically-Based Night Sky Model* —— Lommel-Seeliger 月壤后向散射与满月冲日效应月相模型。
- **Fritz Kasten & Andrew T. Young (Applied Optics 1989)** & **Walter Tape (1994)** —— 大气光学质量恒星低空色散闪烁、双彩虹与六方冰晶日晕/月晕几何光学。
- **Lagarde & de Rousiers (SIGGRAPH 2014)**, **Haber et al. (ACM TOG 2005)** & **Jorge Jimenez (SIGGRAPH 2014)** —— 晨昏对数照度自动曝光、人眼暗视觉普尔钦偏移（Purkinje Shift）与 Interleaved Gradient Noise 屏幕采样抗噪。
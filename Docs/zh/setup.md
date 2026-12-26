# Lighthouse — 设置指南

本指南说明如何从新建项目开始，搭建出一个可以运行的应用，其中包括标题场景、带有背景模块的主页场景，以及一个对话框。  
请从上到下依次进行。每个步骤结束时，项目都处于可以编译的状态。脚本生成器窗口只有在项目可以编译时才能使用。

## 开始之前

- 使用 Unity 6000.0 或更高版本创建一个 URP 项目，例如使用 **Universal 3D** 模板。
- 按照 [README](../../README.zh.md#安装) 的说明安装 1.2.0 或更高版本的包。本指南使用所有的包。最小的组合是 **Lighthouse** 和 **UIComponent**。UIComponent 包含 Lighthouse 所需的 UI 摄像机对象和输入屏蔽器。
- 在较早版本的 Unity 6 中，菜单 **GameObject > UI (Canvas)** 的名称是 **GameObject > UI**。
- 代码中使用 `YourProduct` 这个名称。请替换为自己产品的名称。

### 省略不使用的包

在本指南的代码中，带有包名的标记表示该部分属于这个包：

- 位于行尾的注释表示这一行，例如 `using LighthouseExtends.Language; // Language`。
- 单独占一行的注释表示它下面的一段代码。
- `#region` 表示直到 `#endregion` 为止的全部代码。

不使用某个包时，请不要写入相应的部分。Step 2 和 Step 9 只用于 ScreenStack，Step 3 只用于 TextTable。

## 入门项目

[LighthouseQuickPackage](https://github.com/lisearcheleeds/LighthouseQuickPackage) 是一个已经配置好的空项目。Step 1 到 Step 5 已经完成，并且包含第一个场景和用于对话框的模块场景。克隆之后替换 `YourProduct`，然后从 Step 6 开始添加自己的场景。

---

## 目录

- [Step 1: 生成设置资源](./setup/step1.md)
- [Step 2: ScreenStack 设置](./setup/step2.md)
- [Step 3: TextTable 设置](./setup/step3.md)
- [Step 4: VContainer LifetimeScope 实现](./setup/step4.md)
- [Step 5: Launcher 场景及启动流程](./setup/step5.md)
- [Step 6: 创建场景文件并注册到 Build Settings](./setup/step6.md)
- [Step 7: 生成场景脚本](./setup/step7.md)
- [Step 8: 场景 LifetimeScope 及基类实现](./setup/step8.md)
- [Step 9: 对话框（ScreenStack）](./setup/step9.md)

# Step 2: ScreenStack 设置

## 设置指南 — 目录

- [Step 1: 生成设置资源](./step1.md)
- [Step 2: ScreenStack 设置](./step2.md)
- [Step 3: TextTable 设置](./step3.md)
- [Step 4: VContainer LifetimeScope 实现](./step4.md)
- [Step 5: Launcher 场景及启动流程](./step5.md)
- [Step 6: 创建场景文件并注册到 Build Settings](./step6.md)
- [Step 7: 生成场景脚本](./step7.md)
- [Step 8: 场景 LifetimeScope 及基类实现](./step8.md)
- [Step 9: 对话框（ScreenStack）](./step9.md)

---

> 不使用 ScreenStack 时，可跳过此步骤。

从 Unity 菜单选择 **Lighthouse > Settings > ScreenStackGenerateSettings**。

将生成 `Assets/Settings/Lighthouse/ScreenStackGenerateSettings.asset`。

在 Inspector 中配置以下字段：

| 字段 | 说明 | 本指南中的值 |
|---|---|---|
| Screen Stack Entity Factory Directory Asset | 对话框工厂的输出文件夹 | `Scripts/LighthouseGenerated` |
| Screen Stack Entity Factory Class Name | 生成的工厂的类名 | 保持默认（`ScreenStackEntityFactory`） |
| Screen Stack Entity Factory Namespace | 生成的工厂的命名空间 | `YourProduct.LighthouseGenerated` |
| Screen Stack Entity Factory Template | 用于生成工厂的模板资源 | 保持默认 |
| Screen Stack Dialog Script Output Directory Asset | 对话框脚本的输出文件夹 | `Scripts/View/Dialog` |
| Screen Stack Dialog Script Namespace | 对话框脚本的命名空间 | `YourProduct.View.Dialog` |
| Screen Stack Script Templates | 用于生成对话框脚本的模板资源 | 保持默认 |

第一个对话框将在 [Step 9](./step9.md) 中创建，工厂也会在那时一起生成。

# SqliteDiff

一个基于 WPF 的 SQLite 数据库差异对比工具，用于对比两个 SQLite 文件的表结构与数据差异。

## 技术栈

- .NET Framework 4.8
- WPF
- MVVMLight (`MvvmLightLibs`)
- System.Data.SQLite (`System.Data.SQLite.Core`)

## 功能说明

- 选择两个数据库文件（支持拖放）
- 一键执行差异分析
- 左侧展示数据表列表
  - 有差异的表使用红色前景标记
- 右侧展示双栏对比内容
  - 按数据表字段动态生成多列
  - 支持“只显示差异 / 显示全部”
  - 支持差异高亮（差异单元格标红）
  - 支持关键字搜索
- 左右内容区滚动条联动滚动
- 支持应用图标（`Assets/sd.ico`）

## 项目结构

```text
SqliteDiff/
├─ Assets/                  # 图标资源
├─ Models/                  # 差异结果模型
├─ Services/                # SQLite 对比服务
├─ ViewModels/              # MVVM 视图模型
├─ MainWindow.xaml          # 主界面
├─ MainWindow.xaml.cs       # 交互与动态列/滚动联动
└─ SqliteDiff.csproj
```

## 运行与构建

在解决方案根目录执行：

```powershell
dotnet restore
dotnet build
dotnet run --project .\SqliteDiff\SqliteDiff.csproj
```

## 使用步骤

1. 选择数据库 A 与数据库 B 文件路径（可拖放）。
2. 点击“对比分析”。
3. 在左侧选择目标数据表。
4. 在右侧通过工具条过滤、搜索与高亮查看差异。

## 注意事项

- 建议对比业务表时确保两个库版本来源明确，避免误判。
- 大体量表对比可能耗时较长。
- 若某表缺少主键，将使用 `rowid` 作为行识别依据。

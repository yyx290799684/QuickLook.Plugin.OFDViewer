# QuickLook.Plugin.OFD（基础版）

## 目标

针对当前上传的铁路电子客票 OFD 样例，使用 .NET Framework 4.7.2 解析 ZIP/XML，生成每页 SVG，由 WebView2 显示。项目不使用 Node.js/npm/Java，也不依赖 OFD 第三方 SDK。

## 依赖

1. Windows 10/11。
2. Visual Studio 2019 或 2022。
3. .NET Framework 4.7.2 Developer Pack。
4. 与 QuickLook 主程序版本匹配的 `QuickLook.Common.dll`。
5. NuGet：`Microsoft.Web.WebView2` 版本 `1.0.2903.40`。
6. Microsoft Edge WebView2 Evergreen Runtime。

`System.IO.Compression`、`System.Xml.Linq`、WPF 是 .NET Framework 自带引用，不需要 npm。

## 编译

1. 打开 `QuickLook.Plugin.OFD.csproj`。
2. 在项目属性或 MSBuild 参数中设置 `QuickLookCommonPath`，指向本机已安装/已还原的 `QuickLook.Common.dll`。
3. 还原 NuGet 包。
4. 选择与 QuickLook 主程序一致的架构（通常 x64），编译。
5. 将输出的 `QuickLook.Plugin.OFD.dll` 和 `Web` 目录一起复制到：
   `%AppData%\\QuickLook\\QuickLook.Plugin\\QuickLook.Plugin.OFD\\`
6. 重启 QuickLook 或重新加载插件。

例如：
`msbuild QuickLook.Plugin.OFD.csproj /p:QuickLookCommonPath="C:\\path\\QuickLook.Common.dll" /p:Configuration=Release /p:Platform=x64`

## 当前样例已确认的 OFD 文件结构

- `OFD.xml` -> `Doc_0/Document.xml`
- 页面：`Doc_0/Pages/Page_0/Content.xml`
- 页面尺寸：`209.9733 x 139.9117 mm`
- 模板：`Doc_0/Tpls/Tpl_0/Content.xml`
- 公共字体：`Doc_0/PublicRes.xml`（SimSun、SimHei、DengXian、KaiTi）
- 文档资源：`Doc_0/DocumentRes.xml`
- 图片资源基目录：`Doc_0/Res/`，二维码图片为 `Image_331.png`
- 复合图形资源：CompositeGraphicUnit ID `1111`（税务监制章）

## 当前实现

- 读取 OFD ZIP 容器。
- 解析 OFD.xml、Document.xml、页面 Page XML。
- 解析 PublicRes/DocumentRes 的 BaseLoc。
- 解析字体名称、图片文件位置、复合图形资源位置。
- 页面模板背景先渲染，页面正文后渲染。
- 支持当前样例涉及的 PathObject（M/L/B/C）、TextObject、ImageObject、CompositeObject。
- 支持简单 CTM、DeltaX、填充/描边颜色、线宽和虚线。
- 生成每页独立 SVG，由 WebView2 通过本地虚拟主机加载。
- 上一页、下一页、放大、缩小、适应窗口。

## 已知限制

这不是完整 OFD 1.1 渲染器。尤其以下内容未完整实现：
- OFD 全部路径命令、裁剪区、透明度、图层混合、复杂颜色空间；
- 全部 CTM 与复合图形单元的通用坐标语义；
- 字体嵌入、字形索引、复杂排版、字符旋转/字距的全部情况；
- 图像遮罩、JPEG2000、ICC、渐变和其他特殊资源；
- 注释、书签、附件 UI、签章外观的全部规范细节；
- 加密 OFD 解密和数字签名验证。

复合图形单元的坐标解释在本版按当前样例的图形内容边界做了处理，换其他 OFD 生成器文件需要重新验证。

## 签名和 XBRL

该样例包含 `Doc_0/Signs/` 签名文件及 `Doc_0/Attachs/` 中的 XBRL 附件。此版只渲染可见页面，不验证签名、不判定发票真伪，也不展示附件数据。

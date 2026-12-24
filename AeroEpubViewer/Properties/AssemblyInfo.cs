using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

// GenerateAssemblyInfo=false 时不由 SDK 生成，必须手动声明：
// 让编译器知道整个程序集只在 Windows 上执行（等价 TargetFramework 的 -windows），
// 否则 WinForms/WPF/GDI+ 的每个调用点都会报 CA1416 平台兼容性警告。
[assembly: TargetPlatform("Windows7.0")]
[assembly: SupportedOSPlatform("Windows7.0")]

// 有关程序集的一般信息由以下
// 控制。更改这些特性值可修改
// 与程序集关联的信息。
[assembly: AssemblyTitle("AeroEpubViewer")]
[assembly: AssemblyDescription("https://github.com/Aeroblast/AeroEpubViewer")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyCompany("Aeroblast")]
[assembly: AssemblyProduct("AeroEpubViewer")]
[assembly: AssemblyCopyright("Copyright ©  2019")]
[assembly: AssemblyTrademark("")]
[assembly: AssemblyCulture("")]

// 将 ComVisible 设置为 false 会使此程序集中的类型
//对 COM 组件不可见。如果需要从 COM 访问此程序集中的类型
//请将此类型的 ComVisible 特性设置为 true。
[assembly: ComVisible(false)]

// 如果此项目向 COM 公开，则下列 GUID 用于类型库的 ID
[assembly: Guid("2f684d91-17f0-43b8-b5c4-a814b7d2f898")]

// 程序集的版本信息由下列四个值组成: 
//
//      主版本
//      次版本
//      生成号
//      修订号
//
//可以指定所有这些值，也可以使用“生成号”和“修订号”的默认值
//通过使用 "*"，如下所示:
// [assembly: AssemblyVersion("1.0.*")]
[assembly: AssemblyVersion("0.7.9.0")]
[assembly: AssemblyFileVersion("0.7.9.0")]

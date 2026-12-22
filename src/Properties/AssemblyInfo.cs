using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

[assembly: AssemblyTitle("BarMonitor")]
[assembly: AssemblyDescription("Consumo de CPU, memoria y GPU en la barra de tareas")]
[assembly: AssemblyProduct("BarMonitor")]
[assembly: AssemblyCompany("")]
[assembly: AssemblyCopyright("")]
[assembly: ComVisible(false)]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

// csc does not emit this (MSBuild normally does). Without it the runtime applies legacy quirks.
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

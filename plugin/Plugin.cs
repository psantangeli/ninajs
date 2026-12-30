using System.ComponentModel.Composition;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using NINA.Plugin;
using NINA.Plugin.Interfaces;

[assembly: Guid("5d1b8f0e-6c0f-4f0b-9a51-2f3c8a7e41d6")]
[assembly: AssemblyTitle("JavaScript (proof)")]
[assembly: AssemblyDescription("Runs a JavaScript file from its own panel or as part of an advanced sequence")]
[assembly: AssemblyCompany("Proof of concept")]
[assembly: AssemblyVersion("0.8.2.0")]
[assembly: AssemblyFileVersion("0.8.2.0")]
[assembly: AssemblyMetadata("MinimumApplicationVersion", "3.2.0.9001")]

namespace NinaJs;

[Export(typeof(IPluginManifest))]
public class NinaJsPlugin : PluginBase { }

[Export(typeof(ResourceDictionary))]
public partial class Templates : ResourceDictionary { public Templates() { InitializeComponent(); } }

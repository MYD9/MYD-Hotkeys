param([switch]$Test)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$argsList=@('/nologo','/codepage:65001','/platform:anycpu','/optimize+','/r:System.Web.Extensions.dll','/r:Microsoft.CSharp.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/win32icon:App.ico')
if($Test){$argsList+=@('/target:exe','/main:Tests','/out:Check.exe','Tests.cs')}else{$argsList+=@('/target:winexe','/out:MYD-Hotkeys-v2.7.1.exe')}
& $csc @argsList 'Core.cs' 'Engine.cs' 'Sources.cs' 'Edit.cs' 'Window.cs' 'Skin.cs' 'Profile.cs' 'Actions.cs' 'Picker.cs' 'QuickKeys.cs' 'AppSwitch.cs' 'Software.cs' 'Startup.cs' 'Glass.cs' 'GlassMenus.cs' 'Main.cs'
if($LASTEXITCODE -ne 0){throw 'Build failed'}


} finally { Pop-Location }

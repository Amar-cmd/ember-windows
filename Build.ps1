$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot 'src'
$out = Join-Path $PSScriptRoot 'build'
$checks = Join-Path $out 'checks'
New-Item -ItemType Directory -Force -Path $checks | Out-Null
Push-Location $src
try {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $wpf = Join-Path $framework 'WPF'
    function Build-EmberProgram([string[]] $Options) {
        & "$framework\csc.exe" /nologo /optimize+ /reference:"$wpf\PresentationCore.dll" /reference:"$wpf\PresentationFramework.dll" /reference:"$wpf\WindowsBase.dll" /reference:System.Xaml.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll @Options
        if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
    }
    $sdk=Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata" -Directory | Where-Object {$_.Name -match '^10\.'} | Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1
    $facades=Get-ChildItem "${env:ProgramFiles(x86)}\Reference Assemblies\Microsoft\Framework\.NETFramework" -Directory | Where-Object {$_.Name -like "v4.8*"} | Sort-Object Name -Descending | Select-Object -First 1
    $facades=Join-Path $facades.FullName 'Facades'
    $runtime=Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL\System.Runtime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.dll'
    if (!(Test-Path -LiteralPath $runtime)) { $runtime=Join-Path $facades 'System.Runtime.dll' }
    $winrefs=@("/r:$($sdk.FullName)\Windows.winmd","/r:$runtime","/r:$facades\System.Runtime.InteropServices.WindowsRuntime.dll","/r:$framework\System.Runtime.WindowsRuntime.dll","/r:$framework\System.Runtime.WindowsRuntime.UI.Xaml.dll","/r:$facades\System.Threading.Tasks.dll")
    if (!$sdk -or !(Test-Path "$($sdk.FullName)\Windows.winmd")) { throw "Install the Windows 10 or 11 SDK." }
    $common = $winrefs + @('/win32icon:Ember.ico','/resource:Studio.xaml,Studio.xaml',
        'AssemblyInfo.cs','Pointer.cs','Studio.cs','Tray.cs','Keyboard.cs','MotionInput.cs','PlaybackMeter.cs','Icons.cs','Effects.cs',
        'Aura.cs','Hardware.cs','Devices.cs','WindowsLights.cs','OpenRgb.cs','/r:Microsoft.CSharp.dll')
    Build-EmberProgram @("/out:$checks\Assets.exe",'Pointer.cs','Assets.cs')
    Build-EmberProgram @("/out:$checks\Verify.exe",'Pointer.cs','Verify.cs')
    Build-EmberProgram (@('/target:exe','/main:Ember.TestRunner',"/out:$checks\Tests.exe") + $common + @('Tests.cs'))
    Push-Location $checks
    try {
        & .\Assets.exe
        if ($LASTEXITCODE -ne 0) { throw 'Asset check failed.' }
        & .\Verify.exe
        if ($LASTEXITCODE -ne 0) { throw 'Cursor verification failed.' }
        & .\Tests.exe "$checks\studio.png"
        if ($LASTEXITCODE -ne 0) { throw 'Studio checks failed.' }
    } finally { Pop-Location }
    Build-EmberProgram (@('/target:winexe',"/out:$out\Ember.exe") + $common)
    Write-Output "Tests passed. App ready at $out\Ember.exe"
} finally {
    Pop-Location
}

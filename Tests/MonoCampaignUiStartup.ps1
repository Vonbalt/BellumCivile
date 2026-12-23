param([string]$GameFolder)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/GamePath.ps1"

# Run in a fresh 64-bit Windows PowerShell process. Bannerlord ships Mono as a DLL, not mono.exe.
if (![Environment]::Is64BitProcess) { throw 'Use 64-bit PowerShell for the Bannerlord Mono probe.' }
$game = (Resolve-Path -LiteralPath (Resolve-BellumGameFolder $GameFolder)).Path
$bin = Join-Path $game 'bin\Win64_Shipping_Client'
$mono = (Resolve-Path -LiteralPath (Join-Path $bin 'mono-2.0-sgen.dll')).Path
$output = Join-Path $PSScriptRoot 'SuccessionEngineHarness\bin\Debug\net472'
$probe = Join-Path $output 'SuccessionEngineHarness.exe'
if (!(Test-Path -LiteralPath $probe)) { throw 'Build the Debug SuccessionEngineHarness before running the Mono probe.' }

Add-Type -TypeDefinition @"
using System.Runtime.InteropServices;
public static class BellumMonoProbe {
    [DllImport(@"$mono", CallingConvention = CallingConvention.Cdecl)]
    public static extern void mono_set_dirs(string lib, string etc);
    [DllImport(@"$mono", CallingConvention = CallingConvention.Cdecl)]
    public static extern int mono_main(int argc, [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPStr)] string[] argv);
}
"@

$oldPath = $env:PATH
$oldMonoPath = $env:MONO_PATH
try {
    $env:PATH = "$bin;$oldPath"
    $env:MONO_PATH = "$output;$bin;$bin\mono\lib\mono\4.5;$bin\mono\lib\mono\4.5\Facades"
    [BellumMonoProbe]::mono_set_dirs("$bin\mono\lib", "$bin\mono\etc")
    $arguments = @('mono', $probe, $game, '--campaign-ui-startup')
    $result = [BellumMonoProbe]::mono_main($arguments.Count, $arguments)
    if ($result -ne 0) { throw "Mono campaign UI startup failed (exit $result)." }
}
finally {
    $env:PATH = $oldPath
    $env:MONO_PATH = $oldMonoPath
}

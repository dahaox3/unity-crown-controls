param([Parameter(Mandatory)][string]$AndroidJar,[Parameter(Mandatory)][string]$UnityClasses,[string]$Jdk=$env:JAVA_HOME,[string]$OutputPath)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$classes=Join-Path ([IO.Path]::GetTempPath()) ("unity-crown-javac-"+[guid]::NewGuid())
New-Item -Type Directory -Path $classes | Out-Null
try {
    $sources = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.java' -File | ForEach-Object FullName)
    & "$Jdk/bin/javac.exe" -encoding UTF-8 -source 8 -target 8 -cp "$AndroidJar;$UnityClasses" -d $classes @sources
    if($LASTEXITCODE){throw 'javac failed'}
    $target=if($OutputPath){[IO.Path]::GetFullPath($OutputPath)}else{Join-Path $root 'Runtime/Plugins/Android/UnityCrownMenu.jar'}
    & python -B "$PSScriptRoot/build_archive.py" $classes $target
    if($LASTEXITCODE){throw 'Packing UnityCrownMenu.jar failed'}
} finally {
    $tempBase=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')+'\'
    if([IO.Path]::GetFullPath($classes).StartsWith($tempBase,[StringComparison]::OrdinalIgnoreCase) -and
       (Split-Path $classes -Leaf) -match '^unity-crown-javac-[0-9a-f-]{36}$'){
       Remove-Item -LiteralPath $classes -Recurse -Force
    }
}

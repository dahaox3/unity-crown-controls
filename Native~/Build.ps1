param([Parameter(Mandatory)][string]$AndroidJar,[Parameter(Mandatory)][string]$UnityClasses,[string]$Jdk=$env:JAVA_HOME)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$classes=Join-Path ([IO.Path]::GetTempPath()) ("unity-crown-javac-"+[guid]::NewGuid())
New-Item -Type Directory -Path $classes | Out-Null
try {
    $sources = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.java' -File | ForEach-Object FullName)
    & "$Jdk/bin/javac.exe" -encoding UTF-8 -source 8 -target 8 -cp "$AndroidJar;$UnityClasses" -d $classes @sources
    if($LASTEXITCODE){throw 'javac failed'}
    $target=Join-Path $root 'Runtime/Plugins/Android/UnityCrownMenu.jar'
    & "$Jdk/bin/jar.exe" cf $target -C $classes . -C $PSScriptRoot META-INF
    if($LASTEXITCODE){throw 'jar failed'}
} finally {
    $tempBase=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')+'\'
    if([IO.Path]::GetFullPath($classes).StartsWith($tempBase,[StringComparison]::OrdinalIgnoreCase) -and
       (Split-Path $classes -Leaf) -match '^unity-crown-javac-[0-9a-f-]{36}$'){
       Remove-Item -LiteralPath $classes -Recurse -Force
    }
}

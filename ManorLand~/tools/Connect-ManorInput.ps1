$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/..").Path
[void][Reflection.Assembly]::LoadFrom("$root/toolchain/Unity/Editor/Data/Managed/Unity.Cecil.dll")
$path = "$root/Formal/Assets/Plugins/ManorLand.Game.dll"
$game = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($path)
$crown = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$root/Formal/Library/ScriptAssemblies/UnityCrown.Runtime.dll")
try {
    $module = $game.MainModule
    $controls = $crown.MainModule.GetType('UnityCrown.TouchControls')
    $settings = $module.GetType('GameSettingsManager')
    $apply = $settings.Methods | Where-Object Name -eq 'ApplyScreenMode'
    if ($apply.Body.Instructions.Operand.Name -contains 'ApplyManorDisplay') {
        Write-Output 'Android input and resolution bridge already present'
        return
    }
    $count = 0
    foreach ($type in $module.GetTypes()) {
        foreach ($method in $type.Methods) {
            if (!$method.HasBody) { continue }
            foreach ($inst in $method.Body.Instructions) {
                $from = $inst.Operand
                if ($from -isnot [Mono.Cecil.MethodReference] -or $from.DeclaringType.FullName -ne 'UnityEngine.Input' -or $from.Name -eq 'get_compositionString') { continue }
                $dest = @($controls.Methods | Where-Object { $_.FullName.Replace('UnityCrown.TouchControls::','UnityEngine.Input::') -eq $from.FullName })
                if ($dest.Count -ne 1) { throw "Missing Crown API for $from" }
                $inst.Operand = $module.ImportReference($dest[0])
                $count++
            }
        }
    }
    if ($count -ne 10) { throw "Unexpected release legacy input call count: $count" }
    $width = $settings.Fields | Where-Object Name -eq currentWidth
    $height = $settings.Fields | Where-Object Name -eq currentHeight
    $full = $settings.Fields | Where-Object Name -eq isFullScreen
    $save = $settings.Methods | Where-Object Name -eq SaveSettings
    $signal = $settings.Fields | Where-Object Name -eq ScreenSettingsChanged
    $notify = ($settings.Methods | Where-Object Name -eq UpdateFixedAspectViewportIfNeeded).Body.Instructions.Operand |
        Where-Object { $_ -is [Mono.Cecil.MethodReference] -and $_.DeclaringType.FullName -eq 'System.Action' -and $_.Name -eq 'Invoke' } | Select-Object -First 1
    $display = [Mono.Cecil.MethodReference]::new('ApplyManorDisplay',$apply.ReturnType,$module.ImportReference($controls))
    $display.Parameters.Add([Mono.Cecil.ParameterDefinition]::new($module.TypeSystem.Int32))
    $display.Parameters.Add([Mono.Cecil.ParameterDefinition]::new($module.TypeSystem.Int32))
    $set = $settings.Methods | Where-Object Name -eq SetResolution
    $branch = $set.Body.Instructions | Where-Object { $_.Offset -eq 10 -and $_.OpCode.Name -eq 'brtrue.s' }
    if (!$branch -or !$notify) { throw 'Unexpected release settings body' }
    # Fullscreen is a saved menu option. Android also needs the selected buffer size in that mode.
    $branch.OpCode = [Mono.Cecil.Cil.OpCodes]::Pop
    $branch.Operand = $null
    $il = $apply.Body.GetILProcessor()
    $apply.Body.Instructions.Clear()
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Ldarg_0)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Ldarg_1)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Ldc_I4_1)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Ceq)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Stfld,$full)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Ldarg_0)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Call,$save)
    $render = $il.Create([Mono.Cecil.Cil.OpCodes]::Ldarg_0)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Ldsfld,$signal)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Brfalse_S,$render)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Ldsfld,$signal)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Callvirt,$notify)
    $il.Append($render)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Ldfld,$width)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Ldarg_0)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Ldfld,$height)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Call,$display)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Ret)
    $toggle = $settings.Methods | Where-Object Name -eq ToggleFullScreen
    $il = $toggle.Body.GetILProcessor()
    $toggle.Body.Instructions.Clear()
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Ldarg_0)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Ldarg_0)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Ldfld,$full)
    $fullscreen = $il.Create([Mono.Cecil.Cil.OpCodes]::Ldc_I4_1)
    $commit = $il.Create([Mono.Cecil.Cil.OpCodes]::Call,$apply)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Brfalse_S,$fullscreen)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Ldc_I4_3)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Br_S,$commit)
    $il.Append($fullscreen)
    $il.Append($commit)
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Ret)
    $game.Write("$path.tmp")
} finally {
    $game.Dispose()
    $crown.Dispose()
}
[IO.File]::Move("$path.tmp",$path,$true)
Write-Output "Connected $count input calls and Android display via the original settings save method."

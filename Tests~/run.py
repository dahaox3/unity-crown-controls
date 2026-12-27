# SPDX-License-Identifier: GPL-3.0-only
"""Build and execute the crown input contracts on Windows without launching a Unity player."""
import argparse
from datetime import datetime
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent


def sha(file):
    return hashlib.sha256(file.read_bytes()).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--editor-data", type=Path, default=Path(os.environ.get(
        "UNITY_EDITOR_DATA", "")))
    parser.add_argument("--runtime", type=Path, default=ROOT/"Runtime")
    parser.add_argument("--modules", type=Path, help="Override the Unity Android player Managed folder")
    args = parser.parse_args()
    if str(args.editor_data) == ".":
        parser.error("Pass --editor-data or set UNITY_EDITOR_DATA to the Unity Editor Data folder")
    data, runtime = args.editor_data.resolve(), args.runtime.resolve()
    modules = (args.modules or data/"PlaybackEngines/AndroidPlayer/Variations/il2cpp/Managed").resolve()
    framework = Path(os.environ.get("SystemRoot",r"C:\Windows"))/"Microsoft.NET/Framework64/v4.0.30319"
    dotnet, csc = data/"NetCoreRuntime/dotnet.exe", data/"DotNetSdkRoslyn/csc.dll"
    standard = data/"NetStandard/ref/2.1.0/netstandard.dll"
    unity = [modules/("UnityEngine."+name+"Module.dll") for name in ("Core","SharedInternals")]
    contracts = [runtime/"VirtualInput.cs",runtime/"UnityKeys.cs",
                 runtime/"CrownBinding.cs",runtime/"CrownDefaults.cs",HERE/"VirtualInputContract.cs"]
    runner, config = HERE/"FrameworkRunner.cs", HERE/"FrameworkRunner.exe.config"
    inputs = [dotnet,csc,standard,framework/"mscorlib.dll",framework/"netstandard.dll",*unity,*contracts,runner,config]
    for file in inputs:
        if not file.is_file():
            raise SystemExit("Missing required input: " + str(file))
    out = HERE/"runs"/datetime.now().strftime("%Y%m%d-%H%M%S-%f")
    out.mkdir(parents=True,exist_ok=False)
    print("Output:",out,flush=True)
    receipt = {"result":"incomplete", "source_sha256":{file.name:sha(file) for file in inputs if file!=standard},
               "netstandard_ref_sha256":sha(standard), "stages":{}}
    def save():
        (out/"receipt.json").write_text(json.dumps(receipt,indent=2)+'\n',encoding="utf8")
    def run(stage,cmd):
        print("Running",stage,flush=True)
        env = dict(os.environ,DOTNET_CLI_TELEMETRY_OPTOUT="1",DOTNET_NOLOGO="1",
                   DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1",DOTNET_CLI_HOME=str(out))
        proc = subprocess.run(list(map(str,cmd)),cwd=out,stdout=subprocess.PIPE,
                              stderr=subprocess.STDOUT,env=env,timeout=120)
        log = out/(stage+".log")
        log.write_bytes(proc.stdout)
        msg = proc.stdout.decode('utf-8-sig',errors="replace")
        print(msg.rstrip(),flush=True)
        receipt["stages"][stage]={"exit":proc.returncode,"log":log.name,"sha256":sha(log)}
        if stage=="contract":
            match=re.search(r"^RESULT cases=(\d+) failures=(\d+) checks=(\d+)\s*$",msg,re.M)
            if match:
                receipt.update(cases=int(match[1]),failures=int(match[2]),checks=int(match[3]))
            receipt["pass"] = re.findall(r"^PASS (\w+)",msg,re.M)
            receipt["fail"] = re.findall(r"^FAIL (\w+)",msg,re.M)
            expected = re.findall(r'^\s+Scenario\("(\w+)"',contracts[-1].read_text(encoding="utf-8-sig"),re.M)
            if (not match or not expected or receipt["cases"]!=len(expected) or receipt["failures"]
                    or receipt["pass"]!=expected or receipt["fail"]):
                receipt["result"]="contract_failed"
                save()
                return proc.returncode or 1
        if proc.returncode:
            receipt["result"]=stage+"_failed"
        save()
        return proc.returncode
    save()
    for f in [*unity,config]:
        shutil.copyfile(f,out/f.name)
        if sha(out/f.name)!=sha(f):
            raise RuntimeError("Input changed: " + f.name)
    common=[dotnet,csc,"-nologo","-noconfig","-nostdlib+","-langversion:9","-utf8output",
            "-optimize+","-deterministic+","-platform:anycpu"]
    code=run("compile_contract",[*common,"-target:library","-out:VirtualInputContract.dll",
             "-r:"+str(standard),*["-r:"+p.name for p in unity],*contracts])
    if code:
        return code
    code=run("compile_runner",[*common,"-target:exe","-out:FrameworkRunner.exe",
             "-r:"+str(framework/"mscorlib.dll"),runner])
    if code:
        return code
    receipt["contract_sha256"]=sha(out/"VirtualInputContract.dll")
    receipt["runner_sha256"]=sha(out/"FrameworkRunner.exe")
    code=run("contract",[out/"FrameworkRunner.exe"])
    if code:
        return code
    if any(sha(f)!=receipt["source_sha256"][f.name] for f in contracts):
        receipt["result"]="inputs_changed"
        save()
        return 2
    receipt["result"]="pass"
    save()
    return 0


if __name__ == "__main__":
    sys.exit(main())

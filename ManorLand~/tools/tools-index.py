"""Read only serialized IDs, progression caps and links needed by the Android game tools."""
import json
from pathlib import Path
import re
import yaml

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / 'Formal/Assets'
ROWS = [line.split('\t') for line in (ROOT/'checks/formal-script-types.tsv').read_text('utf-8-sig').splitlines()]
TYPES = {(guid, ident): kind for _,kind,guid,ident in ROWS if kind in
         ('StageData','ScenarioData','RelicData','UnitUpgradeData','MapUIManager')}
SC = re.compile(rb'(?m)^  m_Script: \{fileID: (-?\d+), guid: (\w+), type: \d+\}')


def field(blob, key):
    value = re.search(rb'(?m)^  '+key.encode()+rb': (.*)$',blob)
    if not value: return ''
    value = value[1].strip().decode('utf-8')
    return yaml.safe_load(value) if value.startswith(('"', "'")) else value


def main():
    stages, scenarios, relics, units, pages = set(), {}, set(), {}, []
    defeated, required = set(), set()
    for p in list((ASSETS/'Resources').rglob('*.asset'))+list((ASSETS/'Scenes').glob('*.unity')):
        data=p.read_bytes()
        for m in SC.finditer(data):
            kind=TYPES.get((m[2].decode(),m[1].decode()))
            if not kind:continue
            end=data.find(b'\n--- !u!',m.end())
            part=data[m.start():end if end!=-1 else None]
            if kind=='StageData':
                stages.add(field(part,'stageID'))
                refs=re.search(rb'(?m)^  defeatScenarios:\r?\n((?:  - [^\n]*\n)+)',part)
                if refs:defeated.update(g.decode() for g in re.findall(rb'guid: (\w+)',refs[1]))
                gates=re.search(rb'(?m)^  requiredViewedScenarioIDs:\r?\n((?:  - [^\n]*\n)+)',part)
                if gates:
                    required.update(yaml.safe_load(gates[1].decode('utf-8')))
            elif kind=='ScenarioData':
                guid=re.search(rb'(?m)^guid: (\w+)',Path(str(p)+'.meta').read_bytes())[1].decode()
                scenarios[guid]=field(part,'m_Name')
            elif kind=='RelicData':relics.add(field(part,'relicID'))
            elif kind=='UnitUpgradeData':
                uid=field(part,'unitID');level=int(field(part,'maxLevel'))
                assert uid and level>=1
                units[uid]=level
            elif kind=='MapUIManager':
                refs=re.search(rb'(?m)^  mapPages:\r?\n((?:  - [^\n]*\n)+)',part)
                if refs:pages.append(len(refs[1].splitlines()))
    assert len(stages)==69 and len(scenarios)==101 and len(relics)==8 and len(units)==5 and pages==[3]
    assert '' not in stages|set(scenarios.values())|relics and defeated<=scenarios.keys()
    payload=dict(stages=sorted(stages),scenarios=sorted(set(scenarios.values())|{scenarios[g]+'_DEFEAT' for g in defeated}|required),
                 relics=sorted(relics),units=[{'id':k,'max':v} for k,v in sorted(units.items())],lastPage=pages[0]-1)
    path=ASSETS/'Resources/ManorPort/ToolsIndex.json'
    path.parent.mkdir(exist_ok=True)
    path.write_text(json.dumps(payload,ensure_ascii=False),encoding='utf-8')
    print('Verified stage, scenario, relic and unit counts',len(stages),len(scenarios),len(relics),len(units))


if __name__=='__main__':main()

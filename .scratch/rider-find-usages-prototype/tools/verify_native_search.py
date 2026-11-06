"""Replay a bounded real native-search trace + explicit human UI observation.
Does not execute Find Usages or replace GUI evidence; unknown UI cannot pass.
"""
import argparse, json, re
from pathlib import Path
p=argparse.ArgumentParser()
p.add_argument('log',type=Path)
p.add_argument('--since',required=True,help='HH:MM:SS.mmm within this single-session log')
p.add_argument('--until',required=True)
p.add_argument('--ui-result',choices=['present','missing','unknown'],default='unknown')
p.add_argument('--capture',type=Path)
a=p.parse_args()
lines=[s for s in a.log.read_text(encoding='utf-8-sig',errors='replace').splitlines()
       if a.since <= s[:12] <= a.until and ('WF30 ' in s or 'Find usages search is complete:' in s)]
if a.capture:
    a.capture.write_text('\n'.join(lines)+'\n',encoding='utf-8')
checks={
 'native_search_completed':any('Find usages search is complete: True' in s for s in lines),
 'target_matched':any('CreateReferenceSearcher matching targets=1' in s for s in lines),
 'real_file_in_domain':any('WF30 domain:' in s and 'real.fsm' in s for s in lines),
 'real_file_reached_parser':any('WF30 scan ' in s and 'real.fsm' in s for s in lines),
 'real_file_accepted':any('WF30 accept real.fsm ' in s for s in lines),
 'no_decoy_accepted':not any('WF30 accept decoy.fsm ' in s for s in lines),
 'human_saw_real_file':a.ui_result=='present',
}
print(json.dumps({'checks':checks,'human_observation':a.ui_result,'trace_lines':len(lines)},ensure_ascii=False,indent=2))
print('PASS native result observed' if all(checks.values()) else 'FAIL / INCOMPLETE native result observation')
raise SystemExit(0 if all(checks.values()) else 1)

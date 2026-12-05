# 전투 손맛 검증 증거

상세 과정·실패·판단은 [작업 기록](../../2026-12-05_전투손맛과연계단계별충격연출.md), 실제 검증 코드는 [BattleFeelReview.cs](../../../../AgentScripts/BattleFeelReview.cs).

- `before/`: 82c4b7d 기준, 기본 파티 카엘/린/세라, Slash1~5 각2회와 종류별5회. 최초 프로브의 실측/화면(현 프로브의 신규 포즈 API는 당시 없음).
- `draft/`, `after*`, `final/`, `final-defeat*`: 중간 구현·실패·수정 이력. 폴더명 final은 당시 단계의 명칭이며 최종 채택본은 아래 final-timing이다.
- **`final-timing/`**: 최종 채택 연출, 기본 파티 고정/선택 복원. 실제21재생/94항목. 사망은 적중과 같은 관측 프레임에 시작한다. 사망 캡처의 1000HP/1000피해는 붕괴 검사용 강제 입력이며 게임 밸런스 수치가 아니다.
- `queue-regression/`: 새 정지 구간에서 파동이 늦게 켜지는 기존 큐 검사 실패. `queue-regression-02/`: 수정 후 실제 큐19/역할10/예약·환급21 통과. `queue-final-defeat/`: 사망 추가 및 템포 수정 후 큐19/환급21 통과.
- `health-regression/`: HP/잔상/독/적/광역 등 실제26항목. 관측4894프레임. 사망 추가 전 검사이며, 최종 HP/방어/사망 동기화는 final-timing/에서도 재확인.
- `summary.csv/json`: before와 final-timing에서 Effect=Slash, Rank1~5, Repeat1~2의 평균과 범위. 측정 정의/환경 차이/한계는 작업 기록 참조. 프레임별 극값 누락과 캡처 비용 때문에 시간/정지시간을 성능 개선으로 해석하지 않는다.
- `console-final.json`: 최종 경고/오류0 원본. 실패한 검증 스크립트 실행은 Unity 콘솔과 별개로 CLI 예외를 반환했으며 해당 경위는 작업 기록에 보존했다.
- **후속 `kill-tempo/`**: 사용자의 “속도는 같아야 함/행동도 빨라짐” 정정 반영. before/15쌍→after/15쌍에서 완료 프레임 일치0→15, 공격자 위치/회전/무기 포즈 오차0. after-clamped/3쌍은 실제 피해가 HP1로 잘리는 경우. 총90조건 통과. 이전 final-timing/의 처치 전용 단축은 이 후속에서 제거됐다. 현재 최종 소스는 사망 시작만 적중과 동기화하고 공격·복귀 속도는 생존/처치 공통이다.

## 현재 버전 재현

Unity6000.6.10f1/Pipeline1.0.1/CLI1.3.0에서 해당 프로젝트를 열고, 사용자의 실행 중 세션을 임의로 재시작하지 않는다. 이 작업은 실행 중 Editor가 없어서 직접 검증 Play를 시작했다.

```powershell
$project = 'C:\Users\maru3\ProjectLC'
unity command editor set_auto_tick --project-path $project
unity command editor.playmode set_run_in_background --project-path $project
unity command editor.playmode start --project-path $project
unity status --until-ready --project-path $project --format json
unity command script run --file AgentScripts/BattleFeelReview.cs --entry BattleFeelReview.After --project-path $project --format json
```

검사 입력: 기본 파티 선택, 직접 Effects.Play에 동일 Slash를 단계1~5 각2회 전달. 적0 최대체력1000, damage8/10/12/14/16, healthAfter=1000-damage. 이후 Arrow/Magic/Shield/Buff/Poison, 적 Slash/Magic, 양측 치명타, 방어 흡수6/기존보호막12, 독 틱을 재생한다. 모델 실제 큐 검사는 아래 회귀에서 별도로 수행한다. 4ms polling+frameCount 중복 제거로 Transform/색/HP/보호막/음원/풀을 관측한다. 치명타 뒤에는 실제 정점 alpha0도 확인한다. 비기본 크기/회전에서 준비·적중·붕괴 취소, Effects 비활성/재활성화와 재시작을 검사한다. 입력 모듈은 검사 중만 일시 중지, 종료 시 복원한다. 기존 증거 폴더는 재실행 시 시각 접미사로 보존한다.

회귀는 원본 프로브의 출력 경로만 새 폴더로 치환한 Temp 복사본으로 실행했다. 예:

```powershell
$source = Get-Content AgentScripts/BattleChainReview.cs -Raw
$source = $source.Replace('BattleChainReview','BattleFeelChainRegression')
$source = $source.Replace('Docs/WorkLogs/Evidence/2026-12-02_연계역할','Docs/WorkLogs/Evidence/2026-12-05_전투손맛/repeat-new')
[IO.File]::WriteAllText((Join-Path (Get-Location) 'Temp/BattleFeelChainRegression.cs'), $source)
unity command script run --file Temp/BattleFeelChainRegression.cs --entry BattleFeelChainRegression.Rules --project-path $project
# 같은 복사본의 After, Roles, RetainedQueue를 순서대로 실행. UI 시험은 동시에 실행하지 않는다.
```

끝나면 직접 시작한 Play를 종료하고 원래 false였던 runInBackground/auto_tick을 복원한다. Player 빌드·성능 프로파일·인간 재미/청감 평가는 미실행이다. 최초 캡처는 초안이며 최종 준비/피격/붕괴 화면 검토와 수정 패스를 거쳤다.

동일 동작 재현: 전투 Play에서 `script run --file AgentScripts/BattleKillTimingReview.cs --entry BattleKillTimingReview.After`를 위와 같은 project-path로 실행하고 `BattleKillTimingReview.Clamped`를 이어 실행한다. 숨긴 Canvas 아래 독립 UnitView/복제 Effects를 같은 프레임에 시작·관측한다. 각 쌍의 체력만 달라지고 화면·소리에 테스트 객체가 끼지 않도록 처리한다. Before는 기준 코드에서 실행해 처치 쪽 조기 복귀를 기록한 결과이다. 기존 경로는 재실행 때 시각 접미사로 보존한다.

## 2026-12-05 후속 근접 복귀·전멸 처리

- [근접 기록](../../2026-12-05_근접공격복귀대기조정.md): melee-tempo의 전후20쌍/전체 표본 SVG/UTF 및 카엘 복귀 화면, melee-recovery의 실제94조건, kill-tempo/after-172752 및 after-clamped-172808의90조건. 시간 기준6/20 미달을 유지한다.
- [전멸 기록](../../2026-12-05_적전멸후패시브중단과즉시전환.md): victory-transition의 모델 전후 정수 상태, EditMode 초기 실패/최종7통과, PlayMode3통과, 연계51통과, 과거/현재 콘솔 상태 구분. 이미 사용한 카드 유지와 미사용 비용만 환급을 검증했다.
- 현재 재현은 Assets/Tests의 UTF 사용을 우선한다. 위 역사적 Temp 예시는 당시 실행 내역이며 후속 검사에서는 AgentScripts의 일회성 복사본만 사용·정리했다.

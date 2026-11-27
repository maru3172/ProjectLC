# 전투·편성 구조와 재현 안내

- 기준: `6b8cca1`, 확인/작성: 2026-11-27 KST. 과거 버전 차이는 개별 작업 기록과 Git diff를 참조한다.
- 확인 범위: 아래 소스와 씬/빌드 설정. 플랫폼 실행 파일·멀티플레이·백엔드 동작은 확인하지 않았다. 조사한 게임 규칙/편성에는 서버 요청이나 디스크 저장이 없고, `BattleSetup.selected`가 실행 세션 동안 편성을 보유한다. 설치된 Unity 서비스/패키지의 통신까지 없다는 뜻은 아니다.

## 파일·책임·연결

| 파일/클래스 | 책임·주요 입력/출력 |
|---|---|
| [BattleSetup.cs](../../Assets/Scripts/Battle/BattleSetup.cs) | `BattleCharacter`: 6명/역할/체력/패시브/도발치. `BattleLoadout`: 3명, 캐릭터별 10장/동일 카드 최대 2장·공용/직업 제약·교체/순서/복제/검증. `BattleSetup`: 선택 편성의 static 복사본. |
| [PartySetupScreen.cs](../../Assets/UI/Preparation/PartySetupScreen.cs) | draft 편성, 적 라운드 정보, 캐릭터 클릭/드래그, Validate에 따른 출전 버튼, 전투 씬 전환. |
| [PartyDeckEditor.cs](../../Assets/UI/Preparation/PartyDeckEditor.cs) | 같은 partial 화면의 덱 모달, 카드 추가/삭제/교체/재정렬, 최대 장수/복사 수, 드래그 취소/미리보기. |
| [PartyCharacterDrag.cs](../../Assets/UI/Preparation/PartyCharacterDrag.cs), [PreparationCardInput.cs](../../Assets/UI/Preparation/PreparationCardInput.cs) | EventSystem 포인터/드래그→편성·덱 화면 메서드 호출. |
| [BattleState.cs](../../Assets/Scripts/Battle/BattleState.cs) | Unity 객체 생명주기와 분리한 규칙. 소유 카드 ID/덱/손패/에너지/캐릭터/적/턴/단계, 카드 효과·패시브·피격/반격·독·승패, 도발치 추첨, `BattleAction` 출력. |
| [BattlePlan.cs](../../Assets/Scripts/Battle/BattlePlan.cs) | 최대 5장 `QueuedCard` 예약, 중복/대상/자원 검증, 에너지 예산 계산/취소 시 후속 의존 예약 정리, 적 사망 시 실제 공격 대상 보정. 예약은 원본 전투를 변경하지 않음. |
| [BattleForecast.cs](../../Assets/Scripts/Battle/BattleForecast.cs) | 상태 복사본에 실제 `Play` 규칙을 순서대로 적용. 단계별 비용·대상 유효성·피해/보호막/강화/패시브·큐 1~5 연결 계산. |
| [BattlePassives.cs](../../Assets/Scripts/Battle/BattlePassives.cs) | 패시브 ID/이름/설명/수치·조건과 UI 힌트의 정의. |
| [BattleScreen.cs](../../Assets/UI/Battle/BattleScreen.cs) | 직렬화된 Bindings로 유닛/손패/큐/모달 연결. UI 입력→예약/대상 선택, forecast 렌더, 코루틴 실제 실행→effects, 다음 턴/전투 자동 전환. |
| [BattleCardInput.cs](../../Assets/UI/Battle/BattleCardInput.cs), [BattleAimArrow.cs](../../Assets/UI/Battle/BattleAimArrow.cs) | 카드 호버·드래그·우클릭 취소/손패 전환 잠금, 조준 화살표. |
| [BattleEffects.cs](../../Assets/UI/Battle/BattleEffects.cs) | action 배열을 순서대로 시각화: 이동/투사체/타격/HP 막대/숫자, 큐 연결, 연계 파동·불꽃·섬광·사운드, 턴 시작 9장 연출. 규칙을 다시 적용하는 클래스가 아님. |
| [BattleIllustration.cs](../../Assets/UI/Battle/BattleIllustration.cs) | UI 그래픽 메시로 캐릭터·적·카드/효과 아이콘 그림. |
| [BattleScreenBuilder.cs](../../Assets/Editor/BattleScreenBuilder.cs), [PartySetupBuilder.cs](../../Assets/Editor/PartySetupBuilder.cs), [PartyDeckBuilder.cs](../../Assets/Editor/PartyDeckBuilder.cs) | 기존 씬에 uGUI/TMP 계층·레이아웃·참조를 작성/저장하는 Editor 도구. 게임 실행 로직과 구분. |
| [PartySetup.unity](../../Assets/Scenes/PartySetup.unity), [SampleScene.unity](../../Assets/Scenes/SampleScene.unity) | 편성/전투 씬. [EditorBuildSettings.asset](../../ProjectSettings/EditorBuildSettings.asset)에 이 순서로 등록. |
| [BattleUiChecks.cs](../../AgentScripts/BattleUiChecks.cs), [BattleTargetingChecks.cs](../../AgentScripts/BattleTargetingChecks.cs) | Assets 밖의 Pipeline 실행 검증 스크립트. 씬의 상시 계측/런타임 컴포넌트가 아님. |

## 입력부터 출력까지

```mermaid
flowchart TD
    A[PartySetup 씬: 클릭·드래그] --> B[BattleLoadout draft 변경·Validate]
    B --> C[BattleSetup.Select: Clone으로 세션 저장]
    C --> D[SampleScene LoadSceneAsync]
    D --> E[BattleState: 편성 Clone·소유 카드 생성]
    E --> F[Spawn·초기 Plan/Deal]
    F --> J
    J --> G[손패 선택·대상 지정]
    G --> H[BattlePlan: 최대 5장 예약·에너지 계산]
    H --> I[BattleForecast: 복사본 Play·표시 계산]
    I --> J[BattleScreen.Render: 손패·큐·유닛]
    H --> K[턴 실행: Resolve 코루틴]
    K --> L[ResolveTarget·실제 BattleState.Play]
    L --> M[DrainActions·큐 연결·BattleEffects.Play]
    M --> N[EndTurn: 독·적 공격·반격·승패]
    N -->|계속 전투| R[EndTurn 안에서 Turn++·Plan/Deal]
    N -->|전투 종료| O[적 action 연출·PrepareNextPlayerTurn]
    R --> O
    O -->|Reward| P[NextWave: 체력 유지·상태 초기화·Spawn/Plan/Deal]
    O -->|계속 전투| J
    O -->|Victory/Defeat| Q[성공/실패 표시·새 원정 가능]
    P --> J
```

`EndTurn`은 실제 적 행동을 계산하고 다음 턴까지 상태를 갱신한 뒤 action을 반환한다. 화면은 저장된 action의 `HealthAfter`/`BlockAfter` 등을 순서대로 재생한다. forecast는 원본의 카드 비용/HP를 소비하지 않으며 현재 카드 재생 규칙은 난수를 사용하지 않는다. 복사본의 RNG는 `new Random(0)`이므로 미래에 무작위 카드 효과를 추가할 때는 예측/실행 일치 설계를 다시 검토해야 한다.

### 취소·실패·복구

- 덱/편성의 잘못된 드롭은 preview를 숨기고 draft를 유지한다. 드래그 소스 Disable 시 preview/상태를 정리한다.
- 모달이 열리면 배경 상호작용을 차단한다. 닫을 때 복원한다. 화면 OnDisable에서 등록한 리스너를 제거한다.
- `BattleLoadout.Validate` 실패 시 출전 불가. 씬 미등록은 오류 문구로 표시한다. 비동기 로드 예외/operation 없음은 loading/상호작용 상태를 복원한다. 현재 코드 확인이며 실패 조건의 실플레이 검증은 별도다.
- 큐 취소는 예약만 반환한다. 에너지 생성 카드 취소로 뒤 예약이 비싸지면 감당할 수 없는 후속 예약도 제거한다. 실제 비용은 `Play`에서 한 번 지불한다.
- 플레이어의 예약 대상 적이 먼저 죽으면 `ResolveTarget`이 첫 생존 적으로 보정한다. 적의 예고 대상 아군이 죽으면 `ChooseEnemyTarget`이 생존자의 도발치로 다시 추첨한다. 두 로직의 기준은 다르다.
- `Check`는 아군 전멸→Defeat, 적 전멸→Reward/최종 Victory를 결정한다. 독으로 전멸하면 적 반격 단계에 들어가지 않는다. 다음 전투에서 HP를 회복/부활시키지 않는다.
- 실행 취소/OnDisable은 코루틴·이펙트·조준 화살표·선택·큐를 정리한다. 실패 시 이미 적용한 카드 효과를 트랜잭션으로 되돌리는 구현은 확인되지 않았다.

## 환경·실행·검증 파이프라인

버전은 [ProjectVersion.txt](../../ProjectSettings/ProjectVersion.txt)·[manifest.json](../../Packages/manifest.json)·[packages-lock.json](../../Packages/packages-lock.json)에 고정되어 있다. 확인한 관련 값은 Unity `6000.6.10f1`, Pipeline `1.0.1`, uGUI `2.6.0`, Input System `1.20.1`, URP `17.6.0`, Test Framework `1.8.0`이다. 폰트 원본/TMP 리소스·LFS 규칙도 Git에 포함되어 있다.

1. 해당 버전 Unity와 LFS 에셋/패키지를 확보하고 프로젝트를 연다. 씬 수정이 남아 있다면 먼저 보존한다. 이미 사용자가 실행 중인 Play Mode를 임의로 초기화하지 않는다.
2. `unity status --format json`으로 대상 Editor를 확인한다. 여러 Editor가 있을 수 있어 이후 호출마다 `--project-path <PROJECT>`를 지정한다.
3. 코드 수정 시 `script recompile`→`status --until-ready`→`script recompile_status`. 도메인 재로드 중 일시적인 연결 해제와 실제 컴파일 실패를 구분한다.
4. `unity command script run --file AgentScripts/BattleUiChecks.cs --entry BattleUiChecks.Rules --project-path <PROJECT> --format json`로 순수 규칙을 실행한다. `<PROJECT>`는 실제 루트 경로로 치환한다.
5. UI 검증은 직접 시작한 Play Mode에서 지정 씬/손패/해상도를 준비하고 실행한다. 표시는 `capture game_view -- --source screen` 또는 TMP 텍스트 읽기로 확인한다. 새 Console 오류를 확인하고 검사 시작 전 상태를 복원한다. 구체적 실행·정리 명령은 [보존 결과 E2](Evidence/2026-11-25_전투검증결과.md#e2-ui-컴파일실제-화면문자-확인)를 참조한다.
6. 플랫폼 빌드는 별도 단계다. 현 기록 범위에 실행된 빌드/배포 파이프라인·CI 정의는 확보하지 못했다. 에디터 테스트 통과를 Windows/모바일/Web 배포 성공으로 해석하지 않는다.
7. 커밋은 파일을 명시해 stage하고 `git diff --cached --check`→commit→일반 push→HEAD/remote 비교 순서로 확인한다. 기존 사용자 변경을 섞지 않는다.

Editor 빌더 재실행은 현재 씬을 변경/저장한다. BattleScreenBuilder는 올바른 씬·Play Mode 아님·씬 dirty 아님을 요구한다. 단순 검증을 위해 무조건 빌더부터 실행할 필요는 없다.

## 기존 검사 카탈로그와 상태 해석

아래는 스크립트에 정의된 entry 목록이다. **목록에 존재한다고 과거 실행/통과를 뜻하지 않는다.** 확인된 결과는 개별 기록을 따른다.

| 전제/종류 | `BattleUiChecks` entry | 확인 대상 |
|---|---|---|
| 모델 | `Rules`, `Reservations`, `Loadouts`, `CommonCards`, `SupportWithoutHealing` | 규칙/예산·취소/편성·복사 ID/공용 소유권/지원·체력 유지 |
| 편성 UI Play Mode | `PreparationLayout`, `PreparationPreviewAndDrag`, `DeckGestures`, `DeckLayouts` | 레이아웃/라운드·드래그/물리적 카드 편집/전 캐릭터 설명 넘침 |
| 씬 이동 Play Mode | `PreparationFlow` | 편성→전투→편성의 선택/덱 전달 |
| 전투 UI Play Mode | `Interactions`, `Layout`, `Targeting`, `HitTesting`, `CommonBattleUi`, `TurnStartAndAdvance` | 버튼·예약/레이아웃/조준·드래그/레이캐스트/공용 카드/턴 연출·다음 전투 |
| 화면/타이밍 보조 | `ReviewState(string)`, `ReviewTurnStart(int)`, `SetResolution(int,int)`, `HandTiming` | 재현 화면·중간 연출·해상도·손패 하강 좌표/프레임 값. 일부 메서드는 pause/씬/세션을 바꾸므로 원상복원 필요 |
| 모델 | `BattleTargetingChecks.Rules` | seed 731~739의 도발치 분포/사망·예측 격리/광역 회귀 |

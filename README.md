# Aim Combat Slice

**승리의 여신: 니케(NIKKE)의 전투를 레퍼런스로** 만든 Unity 전투 클라이언트 프로토타입입니다. 엄폐 뒤에서 조준해 쏘는 3인 분대 전투 한 판에 무기 3종, 스킬과 단계형 버스트(I, II, III, 풀 버스트), 상태효과, 보스 부위 파괴와 패턴 저지, 타격감 연출을 넣었습니다. 니케처럼 아군은 2D 일러스트, 적과 배경은 3D입니다. 전투 메커니즘과 화면 구성 방식은 니케를 따랐고, 캐릭터, 적, 배경, 이름, 디자인은 모두 자체 제작입니다.

![보스 등장 연출: WARNING 띠, 붉은 경보 화면, 보스를 비추는 카메라](docs/media/boss-intro.gif)

## 먼저 볼 것

| 무엇을 | 어디서 | 한 줄 요약 |
|---|---|---|
| 엔진과 분리한 전투 계산 | [Core](Assets/_Project/Scripts/Core), [테스트](Tests/AimCombat.Core.Tests) | 피해, 상태효과, 스킬, 버스트를 UnityEngine 참조 없는 어셈블리에 두고 고정소수점과 결정적 난수로 계산합니다. dotnet 테스트 40개 |
| 라이브에서 터질 전투 결함 수정 | [전투 결함을 찾고 고친 기록](#전투-결함을-찾고-고친-기록) | 프레임률에 따라 연사 발수가 달라짐(10초 84발, 정상 100발), 예외 한 번에 패시브 전체 정지, 음수끼리 곱해진 양수 피해, 관통탄 중복 판정 |
| 니케 규칙 역기획과 선택 | [NIKKE_COMBAT_ANALYSIS.md](NIKKE_COMBAT_ANALYSIS.md), [SPEC.md](SPEC.md) | 니케 규칙을 근거 수준과 함께 정리하고, 따른 것과 일부러 다르게 간 것을 이유와 함께 SPEC에 결정으로 남겼습니다 |
| 데이터로 만드는 스킬 | [스킬 데이터와 관리 툴](#스킬-데이터와-관리-툴) | 스킬은 발동 블록과 효과를 조합한 에셋입니다. 두 번째 스킬 세트 9종을 코드 수정 없이 추가했습니다 |
| 리소스와 빌드 | [리소스를 불러오는 방식](#리소스를-불러오는-방식), [빌드 자동화](#빌드-자동화jenkins) | Addressables 씬별 리소스 목록과 보관, Jenkins 로 Windows 와 Android 빌드 |

## 전투 화면

| 강타 예고와 저지 표적 | 풀 버스트 |
|---|---|
| ![보스 강타 예고: 남은 저지 표적 2개를 노린다](docs/media/battle-landscape.jpg) | ![풀 버스트 중 전원 점사, 남은 시간 표시](docs/media/full-burst.jpg) |

| 버스트 컷인 | 휴대폰 세로 화면 |
|---|---|
| ![버스트 I 컷인과 다음 단계 후보](docs/media/burst-cutin.jpg) | <img src="docs/media/battle-portrait.jpg" width="260" alt="세로 화면 전투"> |

한 판의 흐름은 다음과 같습니다.

```text
Boot(로딩 화면), 전투 씬, 스킬 세트 선택, 웨이브 1과 2, 보스 등장 연출, 보스전, 결과(누르거나 R 키로 다시 시작)
```

- 아군 3명(차지형, 연사형, 산탄형)이 엄폐물 뒤에 있고, 고른 한 명을 직접 조준해 쏩니다. 나머지는 스스로 대상을 골라 쏩니다.
- 적은 다가와 엄폐물을 때리는 돌격형, 예고 뒤 멀리서 쏘는 원거리형, 마지막 웨이브의 보스입니다.
- 승리는 제한 시간 안의 보스 처치, 패배는 아군 전원 전투 불능 또는 시간 초과입니다.

## 전투 시스템

| 영역 | 내용 | 코드 |
|---|---|---|
| 조준과 사격 | 마우스와 터치 드래그를 같은 입력 계층으로 받습니다. 무기마다 사격 방식(연사 퍼짐, 차지 충전과 관통, 산탄 다발), 재장전, 엄폐가 다릅니다. 세 무기 모두 히트스캔이고, 발사 주기는 프레임률과 무관합니다. 긴 프레임에서는 밀린 발을 한 발씩 순서대로 맞힙니다 | [Input](Assets/_Project/Scripts/Input), [Weapons](Assets/_Project/Scripts/Weapons), [FireCadence](Assets/_Project/Scripts/Core/Combat/FireCadence.cs) |
| 피해 계산 | 니케 공식 구조를 따라 공격력에서 방어력을 빼고, 치명, 약점, 적정 사거리, 풀 버스트를 한 덧셈 묶음으로 더합니다(치명과 약점을 함께 맞혀도 x3 이 아니라 x2.5). 묶음끼리는 곱하고, 주는 피해 증가와 받는 피해 증가도 따로 곱합니다. 기본 피해와 각 배율은 곱하기 전에 0에서 자릅니다 | [DamageFormula](Assets/_Project/Scripts/Core/Combat/DamageFormula.cs) |
| 상태효과 | 중첩, 갱신, 최댓값, 지속 피해, 행동 불가, 보스 저항 게이지 규칙. 능력치 최종값은 [unity-stat-system](https://github.com/Frenil-client/unity-stat-system) 의 모디파이어로 계산합니다 | [Status](Assets/_Project/Scripts/Core/Combat/Status) |
| 스킬과 버스트 | 캐릭터마다 스킬 1, 스킬 2, 버스트 묶음 2세트를 데이터 에셋으로 두고 전투 전에 고릅니다. 버스트는 I, II, III 단계를 차례로 쓰고 III 단계에서 풀 버스트로 넘어갑니다. 버스트 게이지는 명중마다 차고 보스 명중은 두 배입니다. 차지형의 버스트 I 은 아군 전체의 버스트 쿨다운을 3초 줄입니다 | [Skills](Assets/_Project/Scripts/Core/Combat/Skills), [Data](Assets/_Project/Data) |
| 자동 전투 | 조작하지 않는 아군은 스스로 대상을 고릅니다. 보스가 강타를 예고하면 남은 저지 표적을 먼저 노리고, 풀 버스트 중 조준점이 적 위에 없으면 가장 가까운 적 하나에 함께 쏩니다 | [Squad](Assets/_Project/Scripts/Squad) |
| 적과 보스 | 원거리형은 쏘기 0.6초 전 붉게 맥동하고, 예고 중 기절하면 공격이 취소됩니다. 보스는 탄막, 강타 예고와 돌진, 그로기 패턴이 있고, 양팔은 체력과 손상 단계가 있어 부서집니다. 강타 예고 중 저지 표적을 모두 깎으면 패턴이 취소됩니다 | [Battle](Assets/_Project/Scripts/Battle) |
| 엄폐 | 쏘지 않으면 엄폐하고, 엄폐 중 공격은 엄폐물이 받습니다. Space 를 누르는 동안 분대 전원이 엄폐해 큰 공격을 받아 냅니다 | [SquadController](Assets/_Project/Scripts/Squad/SquadController.cs) |
| 타격감과 연출 | 히트스톱, 카메라 흔들림, 툰 셰이더에 통합한 피격 플래시, 명중 불꽃과 탄피, 피해 숫자. 무기별 프리셋 에셋으로 조절하고 F1 튜닝 패널(에디터)에서 실행 중에 바꿔 저장합니다. 버스트 컷인과 보스 등장은 Timeline 에셋이 움직임을 정하고 코드는 그림, 글, 색만 넣습니다 | [Feel](Assets/_Project/Scripts/Feel) |

## 전투 결함을 찾고 고친 기록

AI(Claude Code, GPT)에게 전투 코드를 검토하게 해 일반 플레이나 화면으로는 드러나지 않는 결함 후보를 찾았습니다. 연사 발사 주기는 고칠 기준을 직접 정했고(발사 수는 프레임률에 좌우되지 않아야 하고, 한 프레임에 밀린 발은 순서대로 처리한다), 나머지 세 건의 수정 방향과 네 건의 코드 수정, 그리고 Core 테스트가 있는 세 건의 테스트 작성과 실행은 Claude Code가 맡았습니다. 화면으로 구분할 수 없는 결함은 수정 전 규칙에서 실패하는 테스트를 먼저 만들고, 수정을 되돌리면 다시 실패하는지(변이 확인)까지 봤습니다.

| 결함 | 원인 | 수정 | 확인 |
|---|---|---|---|
| 연사 무기의 발사 수가 프레임률에 묶임 | 쏠 때마다 다음 발을 "그 프레임 시각 + 간격"으로 잡아, 프레임이 간격을 넘긴 시간이 매번 버려짐 | 발사 판정을 Core 순수 함수로 옮기고 예정 시각을 간격만큼씩 옮김. 긴 프레임에서는 밀린 발을 한 발씩 순서대로 처리하고, 앞 발로 쓰러진 적은 뒤 발이 맞히지 않음. 방아쇠를 새로 누르면 밀린 발을 쏘지 않음 | Core 테스트. 0.1초 간격 무기, 30ms 고정 프레임 10초: 수정 전 84발, 수정 뒤 100발. 약 3fps 에서도 100발. 실제 기기에서는 재지 않음 |
| 이벤트 처리 중 예외 하나로 그 전투의 패시브가 모두 멈춤 | 예외가 나면 처리 중 표시를 되돌리지 않아 그 뒤 처리가 모두 건너뜀 | 처리 중 표시를 `finally` 에서 되돌리고 예외는 그대로 올림. 남은 이벤트는 다음 처리에서 순서대로 | Core 테스트. 구독자가 한 번 예외를 던지는 경우가 수정 전 실패, 수정 뒤 통과 |
| 피해 감소가 크면 양수 피해가 나옴 | 기본 피해와 배율이 둘 다 음수일 때 곱해져 양수가 됨(공격력 50, 방어력 100, 주는 피해 -150% 에서 25) | 곱하기 전에 기본 피해와 각 배율을 0에서 자름 | Core 테스트. 같은 입력에서 최소 피해 1 |
| 관통탄 한 발이 같은 보스를 여러 번 맞힘 | 보스 팔 콜라이더가 몸통과 겹쳐 피해와 버스트 게이지가 두 번 들어가고, 관통 수도 같은 대상이 다 씀 | 한 발은 대상 하나를 한 번만 맞히고 가장 앞 콜라이더가 받음. 관통 수도 대상마다 한 번 셈 | 테스트 없음. 프리팹 콜라이더 수치로 겹침 확인, 에디터 자동 플레이 오류 0. 한 발당 명중 수는 재지 않음 |

더 이른 시기의 사례(세로 화면 HUD 넘침, 적이 등을 보이는 회전, 다시 시작할 때마다 뜨는 로딩 화면, 결과 화면 클릭 무반응, 글꼴 중복)는 [문제와 해결 기록](docs/problem-solving.md)에 문제, 해결, 결과로 남겼습니다.

## 니케 규칙과의 대조

[NIKKE_COMBAT_ANALYSIS.md](NIKKE_COMBAT_ANALYSIS.md)에 니케의 엄폐, 무기, 피해 공식, 버스트, 자동 전투 규칙을 출처와 근거 수준(원문, 실측, 커뮤니티 추정)으로 정리했고, 이 프로젝트와 다른 점은 SPEC 결정으로 닫았습니다.

| 구분 | 예 |
|---|---|
| 니케를 따름 | 명중 횟수로 차는 팀 공용 버스트 게이지, I, II, III 연계와 제한 시간, 공격력에서 방어력을 빼는 기본 피해, 주는 피해와 받는 피해 증가를 따로 곱함, 보스 명중 게이지 2배, 예고 중 약점을 맞혀 패턴 취소 |
| 일부러 다르게 감 | 연사 발수가 프레임률과 무관(니케는 60fps 밑에서 연사가 떨어지고 보정 옵션을 둠). 관통은 콜라이더가 아니라 대상 단위로 셈 |
| 니케 근거가 약해 Aim 의 설계 선택으로 명시 | 풀 버스트 중 공동 표적, 자동 사격의 저지 표적 우선. 차지량에 따른 게이지 차이는 근거가 엇갈려 넣지 않음 |

## 테스트

Core 소스는 한 벌이고, Unity 는 `AimCombat.Core.asmdef`(엔진 참조 금지)로, dotnet 은 `Tests/AimCombat.Core/AimCombat.Core.csproj` 로 같은 파일을 컴파일합니다.

```powershell
dotnet test Tests/AimCombat.Tests.slnx
```

| 묶음 | 내용 |
|---|---|
| [CombatFixTests](Tests/AimCombat.Core.Tests/CombatFixTests.cs) | 위 결함 수정의 회귀 테스트. 발사 주기(고정 프레임 30ms, 30fps, 약 3fps, 다시 누름, 정확히 한 간격 밀림), 이벤트 예외 뒤 처리, 피해 묶음 분리와 음수 차단 |
| [DeterminismTests](Tests/AimCombat.Core.Tests/DeterminismTests.cs), [FixedTests](Tests/AimCombat.Core.Tests/FixedTests.cs), [CopiedCoreTests](Tests/AimCombat.Core.Tests/CopiedCoreTests.cs) | 같은 입력이면 같은 결과, 고정소수점 연산, 이전 프로젝트에서 가져온 Core 도구 |

테스트는 눈으로 확인할 수 없거나 일반 플레이에서 재현되지 않는 결함, 그리고 모든 피해 숫자를 바꾸는 변경의 기준선에만 씁니다. UI, 타격감, 연출은 에디터 자동 플레이 캡처로 확인합니다.

## 스킬 데이터와 관리 툴

스킬은 코드가 아니라 데이터 에셋(ScriptableObject)입니다. 스킬 하나는 발동 블록(언제, 어떤 조건에서)과 효과(무엇을, 어떤 순서로)의 목록이고, 캐릭터 에셋이 스킬 1, 스킬 2, 버스트 세 칸을 세트별로 가집니다.

![스킬 관리 창: 차지형의 스킬 1 약점 개방 사격. 발동 조건, 효과, 설명 템플릿과 미리보기, 실행 순서](docs/media/skill-manager.png)

위 화면은 차지형의 스킬 1입니다. "4초마다(임전 상태에서는 2초마다) 무작위 적 2기에게 약점 개방을 걸고 피해를 준다"를 발동 블록(주기 4초, 상태에 따라 2초)과 효과 두 개(상태효과 부여, 피해 0.8배)로 조합했습니다.

| 기능 | 내용 |
|---|---|
| 조합으로 만드는 스킬 | 트리거(주기, 전투 시작, 버스트 사용, 풀 버스트 시작과 끝, 명중, 약점 명중, 마지막 탄, 재장전, 처치, 피격, 체력 이하 등), 발동 조건(자신의 상태, 풀 버스트 여부, 확률, 재발동 간격), 효과(피해, 상태효과 부여와 해제, 회복, 탄약 채우기, 버스트 쿨다운 감소)를 골라 쌓습니다 |
| 설명 문장 자동 생성 | 설명 템플릿의 `{interval}`, `{Effect_1_count}` 같은 자리표시자를 에셋 값으로 채워, 수치를 바꾸면 게임 안 설명이 따라 바뀝니다 |
| 저장 전 검증 | 저장 전에 Core 의 `SkillValidator` 로 검증합니다. 실행 중 로드와 같은 규칙이라 여기서 통과하면 게임에서도 같은 판정을 받습니다 |
| 실행 중 반영 | 실행 중에 수치를 고치면 진행 중인 전투에 바로 반영됩니다. 발동이나 효과를 더하고 뺀 구성 변경은 R 로 다시 시작하면 등록됩니다 |
| 전체 표 | 모든 캐릭터의 발동 블록, 상태효과의 중첩 규칙과 수치를 한 표로 비교하고, 줄을 누르면 편집 화면으로 갑니다 |

메뉴는 **Aim Combat ▸ 스킬 관리**([SkillManagerWindow](Assets/_Project/Scripts/Data/Editor/SkillManagerWindow.cs))입니다. 스킬, 캐릭터, 상태효과 에셋의 인스펙터도 같은 검증 결과를 보여 줍니다([CombatDataEditors](Assets/_Project/Scripts/Data/Editor/CombatDataEditors.cs)).

| 스킬 세트 선택(가로) | 세로 |
|---|---|
| ![스킬 세트 선택](docs/media/loadout-landscape.jpg) | <img src="docs/media/loadout-portrait.jpg" width="260" alt="세로 스킬 세트 선택"> |

## 리소스를 불러오는 방식

빌드 설정에는 `Boot` 씬 하나만 있습니다. Boot 가 Addressables 를 준비하고 전투 씬을 주소로 엽니다. 전투 씬에는 배경과 관리자만 꺼진 채 저장돼 있고, 씬이 열리면 캐릭터와 적, 데이터를 꽂은 뒤 켜집니다. 씬마다 필요한 리소스 목록을 두고, 씬을 옮길 때 다음 씬이 쓰는 것은 남기고 나머지만 반환합니다.

| 단계 | 로딩 화면 | 새로 불러옴 | 보유 |
|---|---|---|---|
| 처음 실행(Boot 에서 전투로) | 뜸 | 20개 | 19개 |
| 다시 시작(전투에서 전투로) | 안 뜸 | 0개 | 19개 |
| 사격장으로(전투에서 사격장으로) | 안 뜸 | 0개 | 3개(16개 반환) |

<img src="docs/media/loading.jpg" width="480" alt="로딩 화면">

그룹은 Scenes, Characters, Enemies, Data, UI, Shared 여섯 개이고 모두 앱에 들어가는 로컬 그룹입니다. 배포 설정과 빌드 검사는 [unity-lobby-flow](https://github.com/Frenil-client/unity-lobby-flow) 의 `com.frenil.addressables-delivery` 패키지를 씁니다.

## 해상도 대응

- 캔버스 배율은 화면 방향에 따라 기준 해상도를 돌려, 가로든 세로든 짧은 변이 1080 입니다. UI 스택(화면, 팝업, 공유 Dim)은 [unity-ui-system](https://github.com/Frenil-client/unity-ui-system) 패키지를 씁니다.
- 안전 영역의 가로세로 비가 1.3 보다 작으면 세로형 배치를 씁니다. 아군 열은 아래 가운데, 버스트 열은 그 위 오른쪽에 둡니다.
- 세로 화면에서는 카메라가 가로 화각 34도를 지키도록 세로 화각을 넓힙니다(최대 68도).

## 빌드 자동화(Jenkins)

개발 PC 의 Jenkins 가 GitHub `main` 의 [Jenkinsfile](Jenkinsfile)을 읽어 무결성 검사, 플랫폼별 Addressables 빌드, Windows 개발 빌드와 APK 를 만듭니다. Jenkinsfile 과 `ci/` 스크립트는 lobby-flow 배포 패키지의 CI 템플릿에서 시작해, 원격 업로드와 콘텐츠 업데이트 단계를 뺐습니다.

| 빌드 실행(파라미터) | 단계 진행 |
|---|---|
| ![파라미터와 함께 빌드: TARGET, STEPS](docs/media/jenkins-parameters.jpg) | ![단계: Checkout, 무결성 검사, Windows, Android, Post Actions](docs/media/jenkins-stages.jpg) |

![빌드 결과: APK, Windows zip, 단계별 Unity 로그 보관](docs/media/jenkins-build.jpg)

| 단계 | 하는 일 |
|---|---|
| 무결성 검사 | [ci/integrity.ps1](ci/integrity.ps1). Unity 를 띄우지 않고 저장소만 봅니다. JSON 카탈로그 심볼, 빌드 도중 상태가 커밋되지 않았는지, 동적 폰트를 비워 저장했는지, 셰이더 디버그 정보, 업로드 키 유출 |
| Windows | Addressables 전체 빌드, 개발 빌드, zip 보관 |
| Android | Addressables 전체 빌드, 개발 빌드(APK), 보관 |

- `main` 에 커밋이 올라오면 15분 안에 폴링으로 무결성 검사만 돕니다. 빌드는 `TARGET`(both, Windows, Android)과 `STEPS`(addressables+player, addressables)를 골라 실행합니다.
- 플레이어 빌드는 Addressables 결과가 같은 플랫폼, 같은 프로필로 만들어졌는지 확인하고 아니면 거부합니다.

## 실행

**빌드 파일**: [Release](Release) 폴더에 Jenkins 로 만든 개발 빌드가 있습니다(2026-12-17 Jenkins #16, 이 README 의 기능을 모두 포함).

| 파일 | 대상 |
|---|---|
| [AimCombatSlice-Windows.zip](Release/AimCombatSlice-Windows.zip) | Windows 64비트. 압축을 풀고 `AimCombatSlice.exe` 실행 |
| [AimCombatSlice.apk](Release/AimCombatSlice.apk) | Android(ARM64) |

**에디터**: Unity 6000.3.9f1(URP)에서 `Assets/Scenes/Boot.unity` 를 실행합니다. 전투 씬(`Battle.unity`)을 바로 실행해도 되며, 이때는 로딩 화면 없이 씬이 스스로 리소스를 불러옵니다. 실행 파일을 직접 만들 때는 **Tools ▸ Addressables Delivery ▸ 빌드 창**에서 Addressables 를 먼저 빌드합니다.

| 조작 | 키 | 터치 |
|---|---|---|
| 조준, 사격 | 마우스 누른 채 이동 | 드래그 |
| 아군 전환 | Z, X, C | 아군 초상 |
| 버스트 | 숫자 1-5(후보 순서), Q(첫 후보) | 후보 버튼 |
| 전원 엄폐 | Space 누르는 동안 | 없음 |
| 자동 전투, 자동 버스트 | 왼쪽 Shift, Tab | 화면 위 버튼 |
| 연출 켜고 끄기, 튜닝 패널(에디터) | F2, F1 | |
| 다시 시작(결과 화면) | R | 화면 아무 곳 |

## 확인한 범위

| 대상 | 확인 결과 |
|---|---|
| dotnet 테스트 | Core 테스트 40개 통과 |
| 에디터 자동 플레이 | 가로, 세로(1080x2340) 화면에서 한 판(웨이브 2개와 보스) 승리까지 오류 0 |
| Android | Jenkins 로 만든 APK 를 블루스택에서 가로, 세로 모드로 플레이 |
| Windows | 개발 빌드에서 Boot, 로딩, 전투 씬 준비 완료까지 오류 없음(로그) |
| Jenkins | 무결성 검사, Windows 와 Android 의 Addressables 빌드와 플레이어 빌드, 산출물 보관 |

확인하지 못한 것: 실제 기기에서 프레임률별 발사 수, 전원 엄폐와 풀 버스트 공동 표적의 수동 조작 경로는 자동 플레이로 실행되지 않았습니다. 전원 엄폐는 키보드 전용입니다.

## 재사용한 패키지와 코드

| 가져온 것 | 출처 | 이 프로젝트에서 쓴 곳 |
|---|---|---|
| `com.frenil.uisystem` v0.3.1 | [unity-ui-system](https://github.com/Frenil-client/unity-ui-system) | UI 스택. 전투와 사격장 화면, 스킬 세트 선택과 결과 팝업, 공유 Dim. Addressables 프리팹 공급원([AddressablesUIPrefabProvider](Assets/_Project/Scripts/Content/AddressablesUIPrefabProvider.cs))을 꽂아 팝업을 주소로 엽니다 |
| `com.frenil.addressables-delivery` | [unity-lobby-flow](https://github.com/Frenil-client/unity-lobby-flow) | Addressables 프로필과 카탈로그 설정, 빌드 창과 빌드 검사, 리소스 핸들 묶음과 보유 수 기록, Jenkins 템플릿 |
| `com.frenil.stat-system` v3.0.0 | [unity-stat-system](https://github.com/Frenil-client/unity-stat-system) | 전투원 능력치([Combatant](Assets/_Project/Scripts/Core/Combat/Combatant.cs)). 상태효과 합계를 모디파이어로 붙여 최종값을 피해 계산과 이동에 씁니다. 단위 변환은 [StatBridge](Assets/_Project/Scripts/Core/Combat/StatBridge.cs) |
| Synthesis.Core | 이전 프로젝트 SYNTHESIS(DefenceGame) | 고정소수점, 결정적 난수, 틱 누적, CSV 와 문자열 도구는 그대로 복사했습니다. 스킬 계획과 검증은 방식만 가져와 새로 썼습니다. 비교는 [SPEC.md](SPEC.md) 5절 |

## 리소스 출처와 작업 범위

| 대상 | 출처 |
|---|---|
| 아군 일러스트(포즈, 얼굴, 컷인) | GPT 이미지 생성 뒤 보정. 규격과 목록은 [RESOURCES.md](RESOURCES.md) |
| 돌격형, 원거리형 적 3D 모델 | Tripo3D 로 생성 |
| 보스, 엄폐물, 배경 3D 모델 | Blender MCP 로 Blender 에서 생성. 원본은 [ArtSource/Models](ArtSource/Models) |
| 글꼴 | 나눔고딕 Bold(SIL OFL, [라이선스](Assets/_Project/Art/Fonts/OFL.txt)), TextMesh Pro 기본 글꼴 |
| 사운드 | 실행할 때 합성하는 임시음 |

전투 규칙, 수치, 화면 구성과 각 단계의 완료 기준은 [SPEC.md](SPEC.md)와 [PLAN.md](PLAN.md)에 직접 정했습니다. AI(Claude Code)는 구현과 반복 확인(자동 플레이 캡처, 각도와 리소스 수 측정), CI 와 문서 초안에 활용했습니다.

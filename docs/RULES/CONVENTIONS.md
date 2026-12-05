# 만들기·형태·코드 규칙 — CLAUDE.md §1-1 · §1-2 · §1-3 · §2 · §5

> **CLAUDE.md 의 일부다. 구속력은 CLAUDE.md 와 같다.** § 번호는 CLAUDE.md 의 번호를 그대로 쓴다.
> **읽는 시점**: 파일·폴더를 새로 만들기 전 (스크립트·SO·프리팹·씬·테스트), C# 코드를 쓰거나 고치기 전. §1-1 세 줄 선언의 "경로"·"형태" 는 이 문서를 근거로 쓴다.
> 이 내용을 고칠 때는 이 파일만 고친다. CLAUDE.md 에 사본을 두지 않는다.

### 1-1. 만들기 전에 세 줄을 선언한다

파일(스크립트·프리팹·SO·씬)을 새로 만들기 전에 **반드시** 이 셋을 먼저 말한다. 셋이 안 나오면 아직 만들 때가 아니다.

```
목적: 무엇을 해결하는가 (한 줄, "~하기 위해")
경로: Assets/_Project/... (§1-2 지도의 어느 칸인지)
형태: MonoBehaviour | ScriptableObject | static class | struct | interface | 프리팹 | 씬 | 테스트
```

### 1-2. 폴더 지도

우리가 만드는 모든 것은 `Assets/_Project/` 아래에 둔다. 그 바깥은 Unity 템플릿·패키지 영역이다.

```
Assets/
  _Project/
    Scripts/
      Runtime/        런타임 코드      → ProtoHarness.Runtime.asmdef
      Editor/         에디터 전용 코드  → ProtoHarness.Editor.asmdef
      Tests/
        EditMode/     → ProtoHarness.Tests.EditMode.asmdef
        PlayMode/     → ProtoHarness.Tests.PlayMode.asmdef
    Scenes/           씬
    Prefabs/          프리팹
    Data/             ScriptableObject 인스턴스(.asset)
    Art/              Models / Textures / Materials
    Audio/
  Settings/           URP 렌더 파이프라인 설정 (Unity 템플릿 소유, 건드리지 않음)
  TutorialInfo/       템플릿 잔재 (건드리지 않음)
```

- 새 기능 묶음은 `Scripts/Runtime/<기능>/` 로 폴더를 만든다. 파일 15개 넘어가면 하위 분리.
- Editor 전용 코드가 Runtime 폴더에 들어가면 빌드가 깨진다. 반드시 `Editor/` 아래.
- **`art-src/<이름>/`** (리포 루트, `Assets/` 바깥): Blender 원본 `.blend` 와 FBX 후보. Unity 가 읽지 않는다. 쓰는 것은 `blender-artist` 다. FBX 를 `Assets/_Project/Art/Models/` 로 복사하고 Unity 가 임포트하게 하는 것은 승인받은 `unity-implementer` 작업이다. `.blend` 는 `Assets/` 에 두지 않는다 — Unity 6.3 매뉴얼: 독점 형식은 "files fail to import unless you have the corresponding 3D modeling software installed" (`docs/DECISIONS.md` 2026-11-09 "Blender 아트 에이전트").

### 1-3. 형태 규칙

| 대상 | 규칙 |
|---|---|
| 스크립트 파일명 | 타입명과 **정확히** 일치. 파일 하나에 public 타입 하나. |
| 타입명 | PascalCase. 인터페이스 `I` 접두. |
| 네임스페이스 | 폴더 경로를 따른다. `ProtoHarness.Combat`, `ProtoHarness.Editor.Tools` |
| 필드 | `[SerializeField] private` + camelCase. 상수는 PascalCase. |
| ScriptableObject | `[CreateAssetMenu(menuName = "ProtoHarness/<범주>/<이름>")]` 필수 |
| 프리팹 / 씬 | PascalCase (`PlayerRig.prefab`, `Sandbox.unity`) |
| 머티리얼 / 텍스처 | `M_이름`, `T_이름_BaseColor` |
| Blender 원본 / FBX | PascalCase, 같은 이름 쌍 (`art-src/SkywaySign/SkywaySign.blend` → `SkywaySign.fbx`). 머티리얼 슬롯은 `M_이름` |
| 테스트 | `<대상>Tests.cs`, 메서드는 `대상_조건_기대결과` |
| asmdef | 파일명 = 어셈블리명 = `ProtoHarness.<영역>` |

ScriptableObject 의 나머지 형식(읽기 전용 프로퍼티, `OnValidate`, 에셋 이름·위치, 비어 있을 때 처리)은 `docs/DECISIONS.md` 2026-10-02 "첫 ScriptableObject 형식: `EncounterTuning`" 에 있다.

## 2. 새로 만들기 전에 기존 것을 찾는다

**검색 없이 만든 파일은 리뷰에서 되돌린다.**

만들기 전 최소 3연타:
1. `Grep` — 같은 기능/타입명이 이미 있는가
2. `Glob "Assets/_Project/**/*.cs"` — 비슷한 위치에 뭐가 있는가
3. 가장 비슷한 파일 하나를 **끝까지 읽는다**

그리고 보고에 한 줄로 적는다:
- 있으면 → `기존 <파일:줄> 을 참고했고 같은 형식으로 맞춘다`
- 없으면 → `유사 자산 없음. 첫 사례이므로 형식을 정한다` + §3 합의 요청

기존과 다른 스타일(다른 네임스페이스 규칙, 다른 로깅 방식, 다른 폴더)을 도입하려면 그것 자체가 합의 대상이다. 조용히 새 스타일을 섞지 않는다.

> **우리 코드가 이미 있다 (Chain Rush).** 그래서 새 스크립트·SO·테스트는 `Assets/_Project/Scripts/` 의 기존 파일 형식을 따른다 (§2 3연타). 기존에 없는 종류(첫 SO, 첫 EditMode 테스트 등)는 첫 사례이므로 느리게, 합의하고 만든다.

## 5. 실패는 시끄럽게 — 코드

조용히 굴러가는 잘못된 상태가 최악이다. 깨질 거면 즉시, 크게 깨진다. ("에이전트도 시끄럽게" 는 매 작업에 걸려 CLAUDE.md §5 에 남겼다.)

**초기화**
```csharp
private void Awake()
{
    if (target == null)
    {
        Debug.LogError($"{nameof(Foo)}: target 이 비어 있습니다. 인스펙터에서 연결하세요.", this);
        enabled = false;   // 잘못된 상태로 Update 돌지 않는다
        return;
    }
}
```
- 직렬화 참조가 null이면 기본값으로 때우지 말고 위처럼 **끄고 알린다**.
- `Debug.LogError` 두 번째 인자에 `this` 를 넘긴다. Console에서 클릭하면 그 오브젝트가 선택된다.

**예외**
- `try/catch` 는 **복구 계획이 있을 때만**. 복구할 수 없으면 잡지 않는다.
- 잡았으면 반드시 `Debug.LogException(e, this)` 또는 원문이 남는 `LogError`. 삼키지 않는다.
- `catch` 안에서 `return null` / `return default` 로 흐름을 이어가지 않는다.

**계약**
- 잘못된 인자는 `ArgumentException`으로 즉시 던진다. 보정하지 않는다.
- `Debug.Assert` 는 빌드에서 사라진다. 런타임에 반드시 잡아야 하면 명시적 `if` + 로그/예외.
- 인스펙터 설정 오류는 `OnValidate()` 에서 에디터 편집 중에 드러낸다.

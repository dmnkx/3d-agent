# 구조와 결정

## 어셈블리

| 어셈블리 | 역할 | 참조 |
|---|---|---|
| `Alice.Core` | 세션, 모드 전환, 파일 검사, 타이머. Unity를 참조하지 않음 | 없음 |
| `Alice.Avatar` | VRM 로딩, 표정, 시선, 대기 동작 | Core, UniVRM |
| `Alice.Platform` | OS 창 제어 | Core, UniWindowController |
| `Alice.Presentation` | 화면과 연결 | 위 세 개 |
| `Alice.Editor` | 프로젝트 설정과 빌드 | Presentation, URP |

`AgentSession`이 모드와 상태의 단일 기준입니다. `ModeSwitcher`는 창 전환이 성공했을 때만 모드를 바꾸고, 실패하면 원래 창으로 되돌립니다.

## 고정한 버전

| 항목 | 버전 | 이유 |
|---|---|---|
| Unity | 6000.7.1f1 | 6.7 LTS, 2028년 12월까지 지원 |
| URP | 17.7.0 | Unity 6000.7에 포함된 버전 |
| UniVRM | 0.131.5 | VRM 1.0 로더가 0.x를 변환해 읽음 |
| UniWindowController | 0.9.8 | 두 OS의 투명 창 지원. 브랜치가 움직일 수 있어 커밋으로 고정 |

UniVRM과 UniWindowController는 MIT 라이선스입니다.

## 정한 것

- **VRM 0.x도 1.0 로더로 읽습니다.** UniVRM에는 0.x용 URP MToon 셰이더가 없습니다.
- **Windows 상주 모드는 별도의 레이어드 창을 씁니다.** 카메라 그림을 CPU로 읽어 `UpdateLayeredWindow`로 넘기고, 대화 창은 숨깁니다. 그래픽 카드의 화면 출력에 투명도를 맡기는 UniWindowController 방식은 알파가 0이어도 Windows 11에서 검게 나왔고, 사용자의 그래픽 설정에 결과가 달라지면 안 됩니다.
- **macOS 상주 모드는 UniWindowController를 씁니다.** 아직 기기에서 확인하지 않았습니다.
- **Windows는 D3D11만 씁니다.** 확인한 그래픽 API가 이것뿐입니다.
- **HDR을 끕니다.** 기본 32비트 HDR 버퍼에는 알파가 없어 배경이 투명해지지 않습니다.
- **MSAA는 Windows에서 4배, macOS에서는 끕니다.** UniWindowController가 투명 창에는 끄기를 권장합니다.
- **씬과 URP 에셋은 코드로 만듭니다.** `Assets/Alice/Generated`에 생기며 다시 실행해도 결과가 같습니다.

## 알려진 제약

- MToon 외곽선은 나오지 않습니다. URP 렌더러에 UniVRM의 외곽선 기능을 추가해야 합니다.
- URP/Lit은 자주 쓰는 조합만 빌드에 넣습니다. 다른 조합을 쓰는 모델은 재질이 다르게 보일 수 있습니다.
- 화면은 검증용 IMGUI입니다. P1에서 바꿉니다.

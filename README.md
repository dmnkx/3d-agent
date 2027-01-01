# Alice Desktop Agent

Windows와 macOS에서 동작하는 3D AI 데스크톱 에이전트입니다.

현재 P0(기술 검증) 단계입니다. VRM 아바타를 불러오고 대화 창과 투명 상주 창을 오가는 최소 앱만 있으며, AI 대화와 음성은 아직 없습니다.

## 준비

- Unity 6000.7.1f1 (Unity Hub에서 설치)
- Git. Unity가 UniVRM과 UniWindowController를 GitHub에서 받을 때 씁니다.
- macOS 빌드는 Mac에서 만듭니다.

## 실행

1. Unity Hub에서 `UnityProject` 폴더를 엽니다. 처음에는 패키지를 받느라 시간이 걸립니다.
2. 메뉴에서 **Alice > Windows 빌드** 또는 **Alice > macOS 빌드**를 누릅니다. 필요한 설정과 씬은 자동으로 만들어집니다.
3. `UnityProject/Builds`의 앱을 실행하고 **아바타 선택**을 눌러 `.vrm` 파일을 고릅니다. 창에 끌어다 놓아도 됩니다. 다음 실행부터는 마지막 아바타를 자동으로 불러옵니다.

투명 창은 Unity 에디터에서 보이지 않습니다. 반드시 빌드한 앱으로 확인하세요.

Windows의 상주 모드에서는 아바타를 끌어 옮기고, 오른쪽 버튼으로 메뉴를 엽니다.

상주 모드에서 클릭이 통과해 조작할 수 없으면 **Ctrl+Alt+Shift를 0.5초** 누르세요. Mac에서는 Control+Option+Shift입니다.

## 검사

```
dotnet test tools/CoreTests
```

Unity 없이 `Alice.Core`만 검사합니다. 기기에서 확인할 항목은 [docs/P0_DEVICE_TEST.md](docs/P0_DEVICE_TEST.md)에 있습니다.

## 아바타 파일

VRM 파일은 저장소에 올리지 않습니다. 이용 권한이 있는 파일만 쓰세요.

# 웹 프로토타입 원본 보존

- 작성/복사: 2026-11-27 KST. 원래 작업: 2026-11-23 23:27:21~23:38:12 KST.
- 출처: `Documents/Codex/2026-11-23/new-chat`의 outputs 및 work/card-link. 원래 위치는 사용자 프로필 하위이며 개인정보 경로는 생략한다.
- 파일 내용 수정 없이 복사했고 소스/보존본의 SHA-256이 모두 같은 것을 확인했다. 파일 시스템 시각은 개발 시각의 증거로 사용하지 않는다.
- 해시 일치는 2026-11-27에 발견한 원본과 보존본 사이의 확인이다. 11월23일 파일에 대한 독립 서명/커밋이 없어 그때부터 한 바이트도 바뀌지 않았다고 증명하는 것은 아니다.
- 이 폴더의 `.gitattributes`는 보존한 HTML/JS/CJS/CSS/TXT의 Git 줄바꿈 변환을 끈다. JPEG는 기존 binary/LFS 처리를 따른다. 작성한 Markdown 안내는 일반 텍스트 규칙을 따른다.
- 이 폴더는 역사적 증거이다. 현재 Unity 코드가 아니며 오래된 규칙/버그도 보존한다. 수정하지 말고 새 결과는 별도 기록에 남긴다.
- `work/test.cjs`는 상대 `dist/game.js`를 읽는다. 새 측정은 `node Docs/WorkLogs/Evidence/2026-11-23_웹프로토타입/work/test.cjs`로 실행 가능하나 이번 기록 작업에서는 실행하지 않았다.
- `work/export.cjs`는 원래 디렉터리 구조의 ../../outputs를 가정한다. 보존본 위치에서 실행하면 원치 않는 경로에 내보내므로 직접 실행하지 않는다. 재현은 별도 임시 디렉터리에 원래 outputs와 work/card-link/dist 구조를 복원해 수행한다.
- 원래 ZIP은 13888 bytes. 내용 중복을 줄이기 위해 여기에는 복사하지 않았다.

| 파일 | 크기(bytes) | SHA-256 |
|---|---:|---|
| card-game-prototype.html | 36782 | `91237C3F0665160E4E2EAC46E4DE237EC932B9986985A41D521E0D0CFE3663D3` |
| card-game-preview.jpg | 104585 | `DCBFD6CF22056DF8463904CD3846DACE17D318706395B3CE2828939B45A5F89E` |
| 사용안내.txt | 1066 | `BFC78A69AF92C80434C3B951E52CC718AC01F495D094FE902032BE5359191547` |
| work/test.cjs | 2483 | `2D509E9DAA1FFFDD29C3F9C6C2A326CDB36E9502AC45883659EE50A6C03CECA3` |
| work/export.cjs | 1967 | `0196B495D317E67BC9943FB2340E767EEF9D8260299A72ED976FFA081F274E82` |
| work/serve.cjs | 756 | `91BAF5E9D32FDDFB8CEA12BBA3847554ABF3D2536DCCEA670B18F02EC3AEF7B4` |
| work/dist/game.js | 8589 | `40BA9DF53C5A1A9F4CC320F8CABC3BD223ACC9068BC6E2298772B15074511AFB` |
| work/dist/ui.js | 10889 | `9358EFF9462E976CE368CAF1552F545C85DD48C9B0A4978FC92168779707FB7F` |
| work/dist/style.css | 14159 | `0F91D45E9B23C9B0740294538E6D3DCBB2722F473E3AEA10939D03BE3B0A8F8D` |
| work/dist/index.html | 3272 | `E98A7CB955C6CCD874F2DC9FBE375A9E5CD195DB0AD7454431B1FC52CF23E456` |

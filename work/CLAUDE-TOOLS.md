# Claude tools for typeO (list only, nothing installed)
**What:** Claude skills, agents and MCP servers that can help build typeO, ranked. **Where:** work/CLAUDE-TOOLS.md (researched 2026-12-02). Owner decides what gets installed.

| # | Tool | What it does for us | Status / link |
|---|---|---|---|
| 1 | **Unity official plugin** (`unity:using-unity` skills) | Unity's own skill library: gameplay, graphics, UI, builds, performance | **already installed** on this PC |
| 2 | **MCP for Unity** (CoplayDev) | Claude drives the open editor: scenes, assets, scripts, play mode, console | used in Games/3d already · https://github.com/CoplayDev/unity-mcp |
| 3 | `unity` CLI | build, test, run, open projects from the terminal | **already installed** (signed in) |
| 4 | game-studio agents/skills (49 agents, 75 skills) | designer/programmer/QA roles; Games/3d copied them into `.claude/` | in `MyFiles/game-studio/` |
| 5 | Unity-Technologies/skills | official reusable Unity skills (`npx skills add Unity-Technologies/skills`) | https://gh.r-mj.com/Unity-Technologies/skills |
| 6 | awesome-gamedev-agent-skills (Unity plugin, 67 skills) | genre + discipline skills with a router | https://claudeskills.info/plugins/gamedev-skills/awesome-gamedev-agent-skills/unity/ |
| 7 | cc-plugin-unity-gamedev (tjboudreaux, 21 skills) | Cinemachine, NavMesh, Addressables, GAS patterns | https://www.claudepluginhub.com/plugins/tjboudreaux-unity-gamedev |
| 8 | **Blender MCP** (`mcp-for-blender`) | Claude controls Blender; pulls Poly Haven / Sketchfab / Poly Pizza models; fix/rig/convert assets | https://github.com/ahujasid/blender-mcp (needs Blender) |
| 9 | Meshy / Tripo / Hunyuan3D MCP | AI-generated 3D models (paid credits mostly) | via Blender MCP; owner rule: drawings are never AI images, ask first |

Recommendation: 2 (MCP for Unity, same as Games/3d) once the license works; 8 later when we polish art. Skip 5–7 for now: 1 already covers them.

Sources: [CoplayDev/unity-mcp](https://mcpservers.org/servers/github-com-coplaydev-unity-mcp), [Unity skills](https://claude.com/marketplace/plugins/unity), [awesome-gamedev](https://claudeskills.info/skills/gamedev-skills/awesome-gamedev-agent-skills/), [Blender MCP](https://github.com/ahujasid/blender-mcp).

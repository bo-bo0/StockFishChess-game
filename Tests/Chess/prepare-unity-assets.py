"""Prepare stable metadata/configuration; the complete scene is authored by Unity's Editor builder."""
from pathlib import Path
import uuid

ROOT = Path(__file__).resolve().parents[2]
NAMESPACE = uuid.UUID("8ba2b4b0-515d-4a9e-a2db-025c3c807f76")


def guid(path):
    path = Path(path)
    meta = ROOT / (str(path).replace("\\", "/") + ".meta")
    if meta.exists():
        for line in meta.read_text(encoding="utf-8-sig").splitlines():
            if line.startswith("guid:"):
                return line.split(":")[1].strip()
    return uuid.uuid5(NAMESPACE, str(path).replace("\\", "/")).hex


def metadata(path):
    relative = path.relative_to(ROOT)
    meta = Path(str(path) + ".meta")
    if meta.exists():
        return
    header = "fileFormatVersion: 2\nguid: " + guid(relative) + "\n"
    if path.is_dir():
        body = "folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
    elif path.suffix == ".cs":
        body = "MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
    elif path.suffix == ".png":
        body = """TextureImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
  isReadable: 0
  streamingMipmaps: 0
  textureFormat: 1
  maxTextureSize: 256
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {x: 0.5, y: 0.5}
  spritePixelsToUnits: 100
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
  alphaUsage: 1
  alphaIsTransparency: 1
  textureType: 8
  textureShape: 1
  platformSettings: []
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: 5e97eb03825dee720800000000000000
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    elif path.suffix == ".wav":
        body = """AudioImporter:
  externalObjects: {}
  serializedVersion: 7
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 22050
    compressionFormat: 1
    quality: 1
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {}
  forceToMono: 1
  normalize: 1
  loadInBackground: 0
  ambisonic: 0
  3D: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    elif path.suffix == ".asset":
        body = "NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
    elif path.suffix == ".asmdef":
        body = "AssemblyDefinitionImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
    else:
        body = "DefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
    meta.write_text(header + body, encoding="utf-8")


def configuration():
    target = ROOT / "Assets/Chess/Resources/ChessConfiguration.asset"
    target.parent.mkdir(parents=True, exist_ok=True)
    if target.exists():
        return
    data = """%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 0}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: SCRIPT, type: 3}
  m_Name: ChessConfiguration
  m_EditorClassIdentifier: 
  Difficulties:
""".replace("SCRIPT", guid("Assets/Chess/Runtime/ChessConfiguration.cs"))
    for name, desc, mode, skill, elo, think, depth in [
        ("Beginner", "A relaxed opponent for learning the moves.", 0, 20, 1320, 80, 1),
        ("Easy", "Gentle practice with the lowest engine skill.", 1, 0, 1320, 100, 3),
        ("Normal", "A balanced challenge for regular players.", 2, 20, 1320, 250, 0),
        ("Hard", "A stronger, more accurate opponent.", 2, 20, 1800, 500, 0),
        ("Expert", "A demanding tactical challenge.", 2, 20, 2300, 800, 0),
        ("Master", "Very strong play for experienced players.", 2, 20, 2850, 1200, 0),
    ]:
        data += f"  - Name: {name}\n    Description: {desc}\n    Mode: {mode}\n    Skill: {skill}\n    Elo: {elo}\n    ThinkMilliseconds: {think}\n    DepthLimit: {depth}\n    CandidateCount: 16\n    WeakerCandidateChance: 0.85\n"
    for platform, cap, safety in [("DesktopEngine", 2000, 100), ("AndroidEngine", 1500, 150)]:
        data += f"  {platform}:\n    Threads: 1\n    HashMegabytes: 16\n    SafetyMilliseconds: {safety}\n    MaximumThinkMilliseconds: {cap}\n    SearchTimeoutSeconds: 10\n"
    data += "  DefaultPreferences:\n"
    for key, value in [("Version", 1), ("DifficultyIndex", 1), ("Color", 0), ("TimeIndex", 0), ("CustomMinutes", 10), ("IncrementSeconds", 0), ("ShowMoves", 1), ("HighlightLastMove", 1), ("HighlightSelection", 1), ("HighlightCheck", 1), ("Animations", 1), ("Sound", 1), ("AllowUndo", 1), ("AutoQueen", 0)]:
        data += f"    {key}: {value}\n"
    data += "  TimeControls:\n"
    for name, seconds in [("Unlimited", 0), ("Bullet - 1 minute", 60), ("Blitz - 3 minutes", 180), ("Blitz - 5 minutes", 300), ("Rapid - 10 minutes", 600), ("Rapid - 15 minutes", 900), ("Classical - 30 minutes", 1800)]:
        data += f"  - Name: {name}\n    StartingSeconds: {seconds}\n    IncrementSeconds: 0\n"
    data += """  LightSquare: {r: 0.84, g: 0.87, b: 0.82, a: 1}
  DarkSquare: {r: 0.27, g: 0.43, b: 0.39, a: 1}
  SelectedSquare: {r: 0.95, g: 0.74, b: 0.28, a: 0.72}
  LastMoveSquare: {r: 0.78, g: 0.79, b: 0.30, a: 0.45}
  CheckSquare: {r: 0.88, g: 0.23, b: 0.25, a: 0.8}
  LegalMoveColor: {r: 0.05, g: 0.12, b: 0.13, a: 0.4}
  Pieces:
"""
    for color in ["white", "black"]:
        for name in ["pawn", "knight", "bishop", "rook", "queen", "king"]:
            filename = name + ("_white" if color == "white" else "")
            data += "  - {fileID: 21300000, guid: " + guid(f"Assets/Chess/Art/Pieces/{filename}.png") + ", type: 3}\n"
    data += "  MoveDuration: 0.44\n  CaptureDuration: 0.4\n  PanelDuration: 0.16\n  MinimumOpponentResponseSeconds: 1\n"
    for field, filename in [("MoveSound", "move"), ("CaptureSound", "capture"), ("CastleSound", "castle"), ("CheckSound", "check"), ("PromotionSound", "promotion"), ("GameOverSound", "game-over")]:
        data += f"  {field}: {{fileID: 8300000, guid: {guid(f'Assets/Chess/Art/Audio/{filename}.wav')}, type: 3}}\n"
    data += "  SoundVolume: 0.35\n  LogSessionTransitions: 0\n  StartingFen: rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1\n"
    target.write_text(data, encoding="utf-8")


def scene():
    target = ROOT / "Assets/Scenes/ChessGame.unity"
    if not target.exists():
        print("Run Chess > Rebuild Playable Scene (or test-unity.ps1 -Action BakeScene) to author the complete scene.")


if __name__ == "__main__":
    configuration()
    scene()
    for path in sorted((ROOT / "Assets/Chess").rglob("*")):
        if path.suffix != ".meta":
            metadata(path)
    metadata(ROOT / "Assets/Chess")
    metadata(ROOT / "Assets/Scenes/ChessGame.unity")
    metadata(ROOT / "Assets/Stockfish/Runtime/SearchLimits.cs")
    metadata(ROOT / "Assets/StreamingAssets/Chess")
    for path in (ROOT / "Assets/StreamingAssets/Chess").glob("*.txt"):
        metadata(path)
    print("Prepared metadata, configuration and playable scene.")

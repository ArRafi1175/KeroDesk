param([switch]$WithTestImages)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$path = 'builds/camera'
New-Item -ItemType Directory -Force "$path/upstream" | Out-Null

function Save-Input([string]$Url, [string]$File, [string]$Hash) {
    Invoke-WebRequest -Uri $Url -OutFile $File
    if ($Hash -and (Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash -ine $Hash) {
        throw "SHA-256 verification failed for $File."
    }
}

Save-Input 'https://www.python.org/ftp/python/3.13.17/python-3.13.17-embed-amd64.zip' "$path/python-3.13.17-embed-amd64.zip" '9e35319bffedab8b36ad44d8f377cb4f1733bcec257a0b6d04d94f01486ddb38'
Save-Input 'https://storage.googleapis.com/mediapipe-models/gesture_recognizer/gesture_recognizer/float16/1/gesture_recognizer.task' "$path/gesture_recognizer.task" '97952348CF6A6A4915C2EA1496B4B37EBABC50CBBF80571435643C455F2B0482'
Save-Input 'https://raw.githubusercontent.com/google-ai-edge/mediapipe/v0.10.33/LICENSE' "$path/upstream/MediaPipe-LICENSE.txt"
Save-Input 'https://storage.googleapis.com/mediapipe-assets/gesture_recognizer/model_card_hand_gesture_classification_with_faireness_2022.pdf' "$path/upstream/MediaPipe-gesture-model-card.pdf"

if ($WithTestImages) {
    New-Item -ItemType Directory -Force "$path/fixtures" | Out-Null
    foreach ($name in 'victory','thumbs_up') {
        Save-Input "https://storage.googleapis.com/mediapipe-tasks/gesture_recognizer/$name.jpg" "$path/fixtures/$name.jpg"
    }
}
Save-Input 'https://storage.googleapis.com/mediapipe-models/face_landmarker/face_landmarker/float16/1/face_landmarker.task' "$path/face_landmarker.task" '64184E229B263107BC2B804C6625DB1341FF2BB731874B0BCC2FE6544E0BC9FF'

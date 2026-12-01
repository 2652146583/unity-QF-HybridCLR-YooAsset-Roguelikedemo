$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$artRoot=Split-Path $PSScriptRoot -Parent
$manifest=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'AssetManifest.json') -Raw | ConvertFrom-Json
$previewDir=Join-Path $PSScriptRoot 'Editor'
[IO.Directory]::CreateDirectory($previewDir) | Out-Null
$textures=@{}
foreach($asset in $manifest.assets){$textures[$asset.path]=[Drawing.Bitmap]::new((Join-Path (Split-Path $artRoot -Parent) $asset.path.Substring(7)))}
$navy=[Drawing.Color]::FromArgb(25,43,85)
$font=[Drawing.Font]::new('Microsoft YaHei',16,[Drawing.FontStyle]::Bold,[Drawing.GraphicsUnit]::Pixel)
$small=[Drawing.Font]::new('Microsoft YaHei',13,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel)
$brush=[Drawing.SolidBrush]::new($navy)
function GraphicsFor($bitmap){
    $g=[Drawing.Graphics]::FromImage($bitmap)
    $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.TextRenderingHint=[Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    return $g
}
function Sprite($g,[string]$name,[int]$x,[int]$y,[int]$w,[int]$h){
    foreach($a in $manifest.assets){foreach($s in $a.sprites){if($s.name -eq $name){
        $g.DrawImage($textures[$a.path],[Drawing.Rectangle]::new($x,$y,$w,$h),[Drawing.Rectangle]::new($s.x,$s.yTop,$s.width,$s.height),[Drawing.GraphicsUnit]::Pixel)
        return
    }}}
    throw "Missing preview sprite: $name"
}
function SavePreview($bitmap,[string]$name){
    $path=Join-Path $previewDir $name
    $bitmap.Save($path,[Drawing.Imaging.ImageFormat]::Jpeg)
    $meta=Get-Content -LiteralPath (Join-Path $artRoot 'Previews\03_Cardboard_Keep.jpg.meta') -Raw
    $guid=[Guid]::NewGuid().ToString('N')
    if(Test-Path -LiteralPath ($path+'.meta')){ $old=Get-Content -LiteralPath ($path+'.meta') -Raw; if($old -match '(?m)^guid: (.+)$'){$guid=$Matches[1].Trim()} }
    $meta=[regex]::Replace($meta,'(?m)^guid:.*$',"guid: $guid")
    [IO.File]::WriteAllText($path+'.meta',$meta,[Text.UTF8Encoding]::new($false))
}
$loading=[Drawing.Bitmap]::new(512,912);$g=GraphicsFor $loading
try{
    $g.DrawImage($textures['Assets/Art/Loading/loading_background.jpg'],0,0,512,912)
    $g.DrawImage($textures['Assets/Art/Loading/title_logo.png'],50,12,412,206)
    $g.DrawString('正在整理小小堡垒…',$font,$brush,164,755)
    Sprite $g 'progress_track' 66 788 380 38
    Sprite $g 'progress_fill' 77 799 236 16
    $g.DrawString('65%',$small,$brush,242,838)
    SavePreview $loading 'Loading_Layout.jpg'
}finally{$g.Dispose()}
$battle=[Drawing.Bitmap]::new(512,912);$g=GraphicsFor $battle
try{
    $g.DrawImage($textures['Assets/Art/Environment/battlefield.jpg'],0,0,512,912)
    Sprite $g 'button_secondary' 26 42 112 42
    Sprite $g 'icon_timer' 36 48 26 29
    $g.DrawString('90s',$font,$brush,70,52)
    Sprite $g 'button_secondary' 148 42 268 42
    Sprite $g 'icon_health' 158 48 32 30
    $g.FillRectangle([Drawing.Brushes]::MediumSeaGreen,199,55,175,16)
    $g.DrawString('1000 / 1000',$small,[Drawing.Brushes]::White,239,54)
    Sprite $g 'icon_pause' 434 43 44 44
    foreach($p in @(@(70,175),@(324,206),@(215,322),@(84,452))){Sprite $g 'enemy_paper_plane' $p[0] $p[1] 82 82}
    foreach($p in @(@(215,180),@(302,390),@(142,490))){Sprite $g 'enemy_eraser_tank' $p[0] $p[1] 112 112}
    Sprite $g 'aoe_paint_splat' 64 401 223 223
    Sprite $g 'enemy_paper_plane' 123 448 76 76
    Sprite $g 'base_intact' 148 685 216 216
    Sprite $g 'turret_mount' 217 669 78 78
    Sprite $g 'turret_head' 206 620 100 100
    Sprite $g 'projectile_crayon' 244 492 26 52
    Sprite $g 'muzzle_flash' 232 607 48 48
    Sprite $g 'button_skill' 399 789 88 88
    SavePreview $battle 'Battle_Layout.jpg'
}finally{$g.Dispose()}
$pair=[Drawing.Bitmap]::new(1024,912);$g=GraphicsFor $pair
try{$g.DrawImage($loading,0,0);$g.DrawImage($battle,512,0);SavePreview $pair 'Loading_And_Battle.jpg'}finally{$g.Dispose();$pair.Dispose();$loading.Dispose();$battle.Dispose()}
$overview=[Drawing.Bitmap]::new(1024,720);$g=GraphicsFor $overview
try{
    $g.Clear([Drawing.Color]::FromArgb(255,246,226))
    $g.DrawString('纸箱涂鸦堡垒 · 正式素材一览',$font,$brush,24,14)
    $g.DrawImage($textures['Assets/Art/Characters/characters.png'],24,58,512,384)
    $g.DrawImage($textures['Assets/Art/UI/ui.png'],560,58,420,420)
    $g.DrawImage($textures['Assets/Art/VFX/effects.png'],24,466,512,256)
    $g.DrawImage($textures['Assets/Art/Loading/title_logo.png'],568,500,400,200)
    SavePreview $overview 'Asset_Overview.jpg'
}finally{$g.Dispose();$overview.Dispose()}
foreach($texture in $textures.Values){$texture.Dispose()}
$font.Dispose();$small.Dispose();$brush.Dispose()
Get-ChildItem -LiteralPath $previewDir -Filter '*.jpg' | Select-Object Name,Length

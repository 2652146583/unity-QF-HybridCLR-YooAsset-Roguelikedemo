param([string]$SourceManifest = (Join-Path $PSScriptRoot 'Sources.json'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$artRoot = Split-Path $PSScriptRoot -Parent
$sources = Get-Content -LiteralPath $SourceManifest -Raw | ConvertFrom-Json
$encoding = [System.Text.UTF8Encoding]::new($false)
$templatePath = Join-Path (Split-Path $artRoot -Parent) 'Resources\UI\AnswerHintBackground.png.meta'
$metaTemplate = Get-Content -LiteralPath $templatePath -Raw
$script:assets = [System.Collections.Generic.List[object]]::new()
function Canvas([int]$w,[int]$h) { return [System.Drawing.Bitmap]::new($w,$h,[System.Drawing.Imaging.PixelFormat]::Format32bppArgb) }
function Blit($dest,$source,[System.Drawing.Rectangle]$target,[System.Drawing.Rectangle]$crop) {
    $g=[System.Drawing.Graphics]::FromImage($dest)
    try {
        $g.CompositingMode=[System.Drawing.Drawing2D.CompositingMode]::SourceCopy
        $g.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode=[System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.DrawImage($source,$target,$crop,[System.Drawing.GraphicsUnit]::Pixel)
    } finally { $g.Dispose() }
}
function Bounds($bitmap,[System.Drawing.Rectangle]$cell) {
    $minX=$cell.Right; $minY=$cell.Bottom; $maxX=-1; $maxY=-1
    for($y=$cell.Y;$y -lt $cell.Bottom;$y++) { for($x=$cell.X;$x -lt $cell.Right;$x++) {
        if($bitmap.GetPixel($x,$y).A -gt 12) {
            if($x -lt $minX){$minX=$x}; if($x -gt $maxX){$maxX=$x}
            if($y -lt $minY){$minY=$y}; if($y -gt $maxY){$maxY=$y}
        }
    }}
    if($maxX -lt 0){throw 'Empty sprite cell detected'}
    $minX=[Math]::Max($cell.X,$minX-2); $minY=[Math]::Max($cell.Y,$minY-2)
    $maxX=[Math]::Min($cell.Right-1,$maxX+2); $maxY=[Math]::Min($cell.Bottom-1,$maxY+2)
    return [System.Drawing.Rectangle]::new($minX,$minY,$maxX-$minX+1,$maxY-$minY+1)
}
function HashId([string]$value) {
    $md5=[System.Security.Cryptography.MD5]::Create()
    try { return [Convert]::ToHexString($md5.ComputeHash([Text.Encoding]::UTF8.GetBytes($value))).ToLowerInvariant() }
    finally { $md5.Dispose() }
}
function SaveTexture($bitmap,[string]$relative,$sprites=@()) {
    $path=Join-Path $artRoot $relative
    [IO.Directory]::CreateDirectory((Split-Path $path -Parent)) | Out-Null
    $isJpeg=$path.EndsWith('.jpg'); $alpha=if($isJpeg){0}else{1}
    if($isJpeg){
        $codec=[System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
        $ep=[System.Drawing.Imaging.EncoderParameters]::new(1)
        try { $ep.Param[0]=[System.Drawing.Imaging.EncoderParameter]::new([System.Drawing.Imaging.Encoder]::Quality,[long]86); $bitmap.Save($path,$codec,$ep) }
        finally { $ep.Dispose() }
    } else { $bitmap.Save($path,[System.Drawing.Imaging.ImageFormat]::Png) }
    $meta=$metaTemplate
    $guid=HashId ('cardboard-keep/'+$relative)
    if(Test-Path -LiteralPath ($path+'.meta')) {
        $old=[IO.File]::ReadAllText($path+'.meta')
        if($old -match '(?m)^guid: (.+)$'){$guid=$Matches[1].Trim()}
    }
    $limit=if([Math]::Max($bitmap.Width,$bitmap.Height) -gt 512){1024}else{512}
    $mode=if($sprites.Count -gt 0){2}else{1}
    $meta=[regex]::Replace($meta,'(?m)^guid:.*$',"guid: $guid")
    foreach($pair in @(@('enableMipMap',0),@('isReadable',0),@('streamingMipmaps',0),@('maxTextureSize',$limit),@('spriteMode',$mode),@('spriteMeshType',0),@('spriteGenerateFallbackPhysicsShape',0),@('alphaUsage',$alpha),@('alphaIsTransparency',$alpha),@('nPOTScale',0))) {
        $meta=[regex]::Replace($meta,'(?m)^(\s*'+$pair[0]+':)\s*\d+',('$1 '+$pair[1]))
    }
    $table="  internalIDToNameTable: []`n"
    $sheet="  spriteSheet:`n    serializedVersion: 2`n    sprites: []`n"
    $fileTable="    nameFileIdTable: {}`n"
    if($sprites.Count -gt 0){
        $table="  internalIDToNameTable:`n"; $sheet="  spriteSheet:`n    serializedVersion: 2`n    sprites:`n"; $fileTable="    nameFileIdTable:`n"
        for($i=0;$i -lt $sprites.Count;$i++){
            $s=$sprites[$i]; $id=21300000+$i*2; $sid=HashId ($relative+'/'+$s.name)
            $rect=$s.rect; $unityY=$bitmap.Height-$rect.Y-$rect.Height
            $pivot=if($s.pivot){$s.pivot}else{@(0.5,0.5)}
            $border=if($s.border){$s.border}else{0}
            $borders=if($border -is [array]){$border}else{@($border,$border,$border,$border)}
            $table+="  - first:`n      213: $id`n    second: $($s.name)`n"
            $fileTable+="      $($s.name): $id`n"
            $sheet+="    - serializedVersion: 2`n      name: $($s.name)`n      rect:`n        serializedVersion: 2`n        x: $($rect.X)`n        y: $unityY`n        width: $($rect.Width)`n        height: $($rect.Height)`n      alignment: 9`n      pivot: {x: $($pivot[0]), y: $($pivot[1])}`n      border: {x: $($borders[0]), y: $($borders[1]), z: $($borders[2]), w: $($borders[3])}`n      outline: []`n      physicsShape: []`n      tessellationDetail: 0`n      bones: []`n      spriteID: $sid`n      internalID: $id`n      vertices: []`n      indices: `n      edges: []`n      weights: []`n"
        }
    }
    $sheet+="    outline: []`n    physicsShape: []`n    bones: []`n    spriteID: $(HashId $relative)`n    internalID: 0`n    vertices: []`n    indices: `n    edges: []`n    weights: []`n    secondaryTextures: []`n"+$fileTable
    $meta=[regex]::Replace($meta,'(?ms)^  internalIDToNameTable:.*?(?=^  externalObjects:)',[Text.RegularExpressions.MatchEvaluator]{param($m) $table})
    $meta=[regex]::Replace($meta,'(?ms)^  spriteSheet:.*?(?=^  mipmapLimitGroupName:)',[Text.RegularExpressions.MatchEvaluator]{param($m) $sheet})
    [IO.File]::WriteAllText($path+'.meta',$meta,$encoding)
    $descriptors=@($sprites | ForEach-Object { @{name=$_.name;x=$_.rect.X;yTop=$_.rect.Y;width=$_.rect.Width;height=$_.rect.Height;pivot=if($_.pivot){$_.pivot}else{@(0.5,0.5)};border=$_.border} })
    $script:assets.Add(@{path=('Assets/Art/'+$relative.Replace('\','/'));width=$bitmap.Width;height=$bitmap.Height;fileBytes=(Get-Item -LiteralPath $path).Length;rgba32Bytes=$bitmap.Width*$bitmap.Height*4;alpha=[bool]$alpha;spriteCount=if($sprites.Count){$sprites.Count}else{1};sprites=$descriptors})
}
function Source([string]$key) {
    $bmp=[System.Drawing.Bitmap]::new([string]$sources.$key)
    return $bmp
}
# All source images stay outside Assets; only resized runtime textures are written here.
$src=Source 'characters'; $atlas=Canvas 512 384
try {
    if($src.GetPixel(0,0).A -ne 0){throw 'Character sheet has no transparent corner'}
    $cw=[int]($src.Width/3); $ch=[int]($src.Height/2)
    $layout=@(@('base_intact',0,0,0,256),@('base_damaged',5,256,0,256),@('turret_head',1,0,256,128),@('turret_mount',2,128,256,128),@('enemy_paper_plane',3,256,256,128),@('enemy_eraser_tank',4,384,256,128))
    $sprites=@()
    foreach($s in $layout){
        $index=[int]$s[1]; $rect=[Drawing.Rectangle]::new([int]$s[2],[int]$s[3],[int]$s[4],[int]$s[4])
        $crop=[Drawing.Rectangle]::new(($index%3)*$cw,[int][Math]::Floor($index/3)*$ch,$cw,$ch)
        Blit $atlas $src $rect $crop
        $sprites+=@{name=$s[0];rect=$rect;pivot=if($s[0] -eq 'turret_head'){@(0.5,0.35)}else{@(0.5,0.5)}}
    }
    SaveTexture $atlas 'Characters\characters.png' $sprites
} finally {$src.Dispose();$atlas.Dispose()}
foreach($group in @(@('ui',4,4,'UI\ui.png'),@('vfx',4,2,'VFX\effects.png'))){
    $src=Source $group[0];$cols=[int]$group[1];$rows=[int]$group[2];$atlas=Canvas ($cols*128) ($rows*128)
    try {
        if($src.GetPixel(0,0).A -gt 4){throw "$($group[0]) sheet has no transparent corner"}
        Blit $atlas $src ([Drawing.Rectangle]::new(0,0,$atlas.Width,$atlas.Height)) ([Drawing.Rectangle]::new(0,0,$src.Width,$src.Height))
        $names=if($group[0] -eq 'ui'){@('button_primary','button_secondary','panel_kraft','panel_paper','icon_health','icon_timer','icon_pause','icon_restart','button_skill','icon_trophy','icon_defeat','icon_star','progress_track','progress_fill','icon_flag','icon_sound')}else{@('projectile_crayon','muzzle_flash','hit_spark','aoe_paint_splat','aoe_radius_ring','move_dust','win_confetti','explosion_paper')}
        $sprites=@()
        for($i=0;$i -lt $names.Count;$i++){
            $rect=[Drawing.Rectangle]::new(($i%$cols)*128,[int][Math]::Floor($i/$cols)*128,128,128)
            if($group[0] -eq 'ui'){
                # The source skill sticker extends two pixels into the next row.
                # Select the progress track itself without including that neighboring fragment.
                if($i -eq 12){$rect=[Drawing.Rectangle]::new($rect.X,$rect.Y+16,$rect.Width,$rect.Height-16)}
                $rect=Bounds $atlas $rect
            }
            $border=if($i -lt 2 -and $group[0] -eq 'ui'){@(28,14,28,14)}elseif($i -lt 4 -and $group[0] -eq 'ui'){12}elseif($i -eq 12 -and $group[0] -eq 'ui'){@(24,10,24,10)}elseif($i -eq 13 -and $group[0] -eq 'ui'){@(18,12,18,12)}else{0}
            $sprites+=@{name=$names[$i];rect=$rect;border=$border}
        }
        SaveTexture $atlas $group[3] $sprites
    }finally{$src.Dispose();$atlas.Dispose()}
}
foreach($item in @(@('battlefield','Environment\battlefield.jpg',512,912),@('loading','Loading\loading_background.jpg',512,912),@('logo','Loading\title_logo.png',512,256))){
    $src=Source $item[0];$dest=Canvas ([int]$item[2]) ([int]$item[3])
    try {
        if($item[0] -eq 'logo' -and $src.GetPixel(0,0).A -ne 0){throw 'Logo has no transparent corner'}
        Blit $dest $src ([Drawing.Rectangle]::new(0,0,$dest.Width,$dest.Height)) ([Drawing.Rectangle]::new(0,0,$src.Width,$src.Height))
        SaveTexture $dest $item[1]
    }finally{$src.Dispose();$dest.Dispose()}
}
$report=@{generatedAt=[DateTimeOffset]::Now.ToString('o');renderer='System.Drawing: mechanical resize, packing and format conversion only';sprites=($script:assets | Measure-Object -Property spriteCount -Sum).Sum;fileBytes=($script:assets | Measure-Object -Property fileBytes -Sum).Sum;rgba32Bytes=($script:assets | Measure-Object -Property rgba32Bytes -Sum).Sum;assets=$script:assets}
[IO.File]::WriteAllText((Join-Path $PSScriptRoot 'AssetManifest.json'),($report | ConvertTo-Json -Depth 10),$encoding)
$report | Select-Object sprites,fileBytes,rgba32Bytes | ConvertTo-Json

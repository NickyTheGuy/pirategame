Add-Type -AssemblyName System.Drawing
$names='SandRunner','CopperTips','RibbonGrass','TidalRush','MistPlume','Foxtail','GaleGrass','SaltMat','LimeFan','BlueDune','StrawCurl','SeaOats'
$cm=19,41,58,96,114,77,53,17,34,68,45,115
$font=[Drawing.Font]::new("Segoe UI",15,[Drawing.FontStyle]::Bold)
$sub=[Drawing.Font]::new("Segoe UI",12)
$ink=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml("#193937"))
foreach($total in 7,12){
    $b=[Drawing.Bitmap]::new(1440,([math]::Ceiling($total/4)*354))
    $g=[Drawing.Graphics]::FromImage($b)
    $g.Clear([Drawing.ColorTranslator]::FromHtml("#F9F6EE"))
    $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.TextRenderingHint=[Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    for($i=0;$i -lt $total;$i++){
        $x=($i%4)*360;$y=[math]::Floor($i/4)*354
        $im=[Drawing.Image]::FromFile("$PSScriptRoot/Catalog/$($names[$i]).png")
        $g.DrawImage($im,$x+6,$y+6,348,277)
        $im.Dispose()
        $label=$names[$i] -creplace '([a-z])([A-Z])','$1 $2'
        $g.DrawString($label,$font,$ink,$x+15,$y+295)
        $g.DrawString("$($cm[$i]) cm",$sub,$ink,$x+270,$y+299)
    }
    if($total -eq 7){
        $g.FillRectangle($ink,1086,360,348,327)
        $g.DrawString('SAN TELMO   /   02',$sub,[Drawing.Brushes]::Wheat,1114,406)
        $g.DrawString('Seven coastal grasses',$font,[Drawing.Brushes]::White,1114,458)
        $g.DrawString("Blender studies`nEach plant shown to fit",$sub,[Drawing.Brushes]::White,1114,531)
    }
    $b.Save("$PSScriptRoot/Grass$total.png");$g.Dispose();$b.Dispose()
}
$font.Dispose();$sub.Dispose();$ink.Dispose()

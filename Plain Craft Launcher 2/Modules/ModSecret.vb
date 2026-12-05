'由于包含加解密等安全信息，本文件中的部分代码已被删除

Friend Module ModSecret

    '标注 PCL 的不同分支，仅用于替换标记
    Public Const VersionBranchMain As String = "OpenSource"
    '在开源版的注册表与常规版的注册表隔离，以防数据冲突
    Public Const RegFolder As String = "PCLDebug"
    '用于微软登录的 ClientId
    Public OAuthClientId As String = If(Environment.GetEnvironmentVariable("PCL_MS_CLIENT_ID"), "fe72edc2-3a6f-4280-90e8-e2beb64ce7e1")
    'CurseForge API Key
    Public CurseForgeAPIKey As String = If(Environment.GetEnvironmentVariable("PCL_CURSEFORGE_API_KEY"), "")
    '用于匿名数据收集的腾讯云日志服务上报 URL，形如 https://{region}.cls.tencentcs.com/track?topic_id={topic_id}
    Public Const ClsBaseUrl As String = ""

#Region "网络鉴权"

    Public Const RestrictMcDownload As Boolean = False
    Friend Function SecretCdnSign(UrlWithMark As String) As String
        If Not UrlWithMark.EndsWithF("{CDN}") Then Return UrlWithMark
        Return UrlWithMark.Replace("{CDN}", "").Replace(" ", "%20")
    End Function
    ''' <summary>
    ''' 设置 Headers 的 UA、Referer。
    ''' </summary>
    Friend Sub SecretHeadersSign(Url As String, ByRef Req As HttpRequestMessage, Optional SimulateBrowserHeaders As Boolean = False)
        If Not Req.Headers.UserAgent.Any Then
            If Url.Contains("baidupcs.com") OrElse Url.Contains("baidu.com") Then
                Req.Headers.Add("User-Agent", "LogStatistic")  '#4951
            ElseIf SimulateBrowserHeaders Then
                Req.Headers.Add("User-Agent", $"PCL2/{VersionBaseName}.{CInt(BuildType)} Mozilla/5.0 AppleWebKit/537.36 Chrome/63.0.3239.132 Safari/537.36")
            Else
                Req.Headers.Add("User-Agent", $"PCL2/{VersionBaseName}.{CInt(BuildType)}")
            End If
        End If
        If Not SimulateBrowserHeaders Then Req.Headers.Add("Referer", $"http://{VersionCode}.open.pcl2.server/")
        If Url.Contains("api.curseforge.com") OrElse Url.Contains("forgecdn.net") Then Req.Headers.Add("x-api-key", CurseForgeAPIKey)
    End Sub

#End Region

#Region "主题"

    Public Color1 As New MyColor(52, 61, 74)
    Public Color2 As New MyColor(11, 91, 203)
    Public Color3 As New MyColor(19, 112, 243)
    Public Color4 As New MyColor(72, 144, 245)
    Public Color5 As New MyColor(150, 192, 249)
    Public Color6 As New MyColor(213, 230, 253)
    Public Color7 As New MyColor(222, 236, 253)
    Public Color8 As New MyColor(234, 242, 254)
    Public ColorBg0 As New MyColor(150, 192, 249)
    Public ColorBg1 As New MyColor(190, Color7)
    Public ColorGray1 As New MyColor(64, 64, 64)
    Public ColorGray2 As New MyColor(115, 115, 115)
    Public ColorGray3 As New MyColor(140, 140, 140)
    Public ColorGray4 As New MyColor(166, 166, 166)
    Public ColorGray5 As New MyColor(204, 204, 204)
    Public ColorGray6 As New MyColor(235, 235, 235)
    Public ColorGray7 As New MyColor(240, 240, 240)
    Public ColorGray8 As New MyColor(245, 245, 245)
    Public ColorSemiTransparent As New MyColor(1, Color8)

    Public ThemeNow As Integer = -1
    Public ColorHue As Integer = 210, ColorSat As Integer = 85, ColorLightAdjust As Integer = 0, ColorHueTopbarDelta As OneOf(Of Integer, Integer()) = 0
    Public ThemeDontClick As Integer = 0

    ''' <summary>当前是否启用了深色模式。</summary>
    Public IsDarkMode As Boolean = False
    ''' <summary>卡片/弹窗底色。</summary>
    Public ColorCard As New MyColor(245, 255, 255, 255)

    ''' <summary>读取系统当前是否使用深色外观（Windows 设置 → 个性化 → 颜色 → 选择默认应用模式）。</summary>
    Private Function IsSystemDarkTheme() As Boolean
        Try
            Dim Key As Microsoft.Win32.RegistryKey = Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")
            If Key IsNot Nothing Then
                Dim Raw As Object = Key.GetValue("AppsUseLightTheme")
                If Raw IsNot Nothing Then Return CInt(Raw) = 0
            End If
        Catch
        End Try
        Return False
    End Function
    Public Sub ThemeRefresh(Optional NewTheme As Integer = -1)
        Try
            If ThemeNow = NewTheme AndAlso NewTheme >= 0 Then Return
            If NewTheme >= 0 Then ThemeNow = NewTheme

            '读取深色模式设置：勾选「跟随系统」时跟随 Windows 外观，否则按「深色模式」开关（设置尚未注册完成时忽略）
            Dim DarkOn As Boolean = False
            Dim FollowSystem As Boolean = False
            Try
                DarkOn = Settings.Get(Of Boolean)("UiLauncherThemeDark")
                FollowSystem = Settings.Get(Of Boolean)("UiLauncherThemeFollowSystem")
            Catch
            End Try
            Dim UseDark As Boolean = If(FollowSystem, IsSystemDarkTheme(), DarkOn)
            IsDarkMode = UseDark

            Dim ColorHalfWhite As MyColor
            Dim ColorSemiWhite As MyColor
            Dim ColorSidebar As MyColor
            If UseDark Then
                '深色模式：背景压暗、文字提亮，主色调仍跟随所选主题色
                Color1 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.14, 92)
                Color2 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.9, 70)
                Color3 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.85, 79)
                Color4 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.8, 87)
                Color5 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.32, 42)
                Color6 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.26, 32)
                Color7 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.2, 26)
                Color8 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.16, 22)
                ColorBg0 = Color5
                ColorBg1 = New MyColor(190, Color7)
                ColorGray1 = New MyColor(237, 237, 237)
                ColorGray2 = New MyColor(207, 207, 207)
                ColorGray3 = New MyColor(166, 166, 166)
                ColorGray4 = New MyColor(128, 128, 128)
                ColorGray5 = New MyColor(92, 92, 92)
                ColorGray6 = New MyColor(60, 60, 60)
                ColorGray7 = New MyColor(52, 52, 52)
                ColorGray8 = New MyColor(45, 45, 45)
                ColorCard = New MyColor(245, Color8)
                ColorHalfWhite = New MyColor(22, 255, 255, 255)
                ColorSemiWhite = New MyColor(187, Color7)
                ColorSidebar = New MyColor(241, Color8)
            Else
                Color1 = New MyColor().FromHSL2(ColorHue, ColorSat * 0.2, 25 + ColorLightAdjust * 0.3)
                Color2 = New MyColor().FromHSL2(ColorHue, ColorSat, 45 + ColorLightAdjust)
                Color3 = New MyColor().FromHSL2(ColorHue, ColorSat, 55 + ColorLightAdjust)
                Color4 = New MyColor().FromHSL2(ColorHue, ColorSat, 65 + ColorLightAdjust)
                Color5 = New MyColor().FromHSL2(ColorHue, ColorSat, 80 + ColorLightAdjust * 0.4)
                Color6 = New MyColor().FromHSL2(ColorHue, ColorSat, 91 + ColorLightAdjust * 0.1)
                Color7 = New MyColor().FromHSL2(ColorHue, ColorSat, 95)
                Color8 = New MyColor().FromHSL2(ColorHue, ColorSat, 97)
                ColorBg0 = Color4 * 0.4 + Color5 * 0.4 + ColorGray4 * 0.2
                ColorBg1 = New MyColor(190, Color7)
                ColorGray1 = New MyColor(64, 64, 64)
                ColorGray2 = New MyColor(115, 115, 115)
                ColorGray3 = New MyColor(140, 140, 140)
                ColorGray4 = New MyColor(166, 166, 166)
                ColorGray5 = New MyColor(204, 204, 204)
                ColorGray6 = New MyColor(235, 235, 235)
                ColorGray7 = New MyColor(240, 240, 240)
                ColorGray8 = New MyColor(245, 245, 245)
                ColorCard = New MyColor(245, 255, 255, 255)
                ColorHalfWhite = New MyColor(85, 255, 255, 255)
                ColorSemiWhite = New MyColor(187, 255, 255, 255)
                ColorSidebar = New MyColor(241, 255, 255, 255)
            End If

            ColorSemiTransparent = New MyColor(1, Color8)
            Application.Current.Resources("ColorBrush1") = New SolidColorBrush(Color1)
            Application.Current.Resources("ColorBrush2") = New SolidColorBrush(Color2)
            Application.Current.Resources("ColorBrush3") = New SolidColorBrush(Color3)
            Application.Current.Resources("ColorBrush4") = New SolidColorBrush(Color4)
            Application.Current.Resources("ColorBrush5") = New SolidColorBrush(Color5)
            Application.Current.Resources("ColorBrush6") = New SolidColorBrush(Color6)
            Application.Current.Resources("ColorBrush7") = New SolidColorBrush(Color7)
            Application.Current.Resources("ColorBrush8") = New SolidColorBrush(Color8)
            Application.Current.Resources("ColorBrushBg0") = New SolidColorBrush(ColorBg0)
            Application.Current.Resources("ColorBrushBg1") = New SolidColorBrush(ColorBg1)
            Application.Current.Resources("ColorObject1") = CType(Color1, Color)
            Application.Current.Resources("ColorObject2") = CType(Color2, Color)
            Application.Current.Resources("ColorObject3") = CType(Color3, Color)
            Application.Current.Resources("ColorObject4") = CType(Color4, Color)
            Application.Current.Resources("ColorObject5") = CType(Color5, Color)
            Application.Current.Resources("ColorObject6") = CType(Color6, Color)
            Application.Current.Resources("ColorObject7") = CType(Color7, Color)
            Application.Current.Resources("ColorObject8") = CType(Color8, Color)
            Application.Current.Resources("ColorObjectBg0") = CType(ColorBg0, Color)
            Application.Current.Resources("ColorObjectBg1") = CType(ColorBg1, Color)
            '灰度色表
            Application.Current.Resources("ColorBrushGray1") = New SolidColorBrush(ColorGray1)
            Application.Current.Resources("ColorBrushGray2") = New SolidColorBrush(ColorGray2)
            Application.Current.Resources("ColorBrushGray3") = New SolidColorBrush(ColorGray3)
            Application.Current.Resources("ColorBrushGray4") = New SolidColorBrush(ColorGray4)
            Application.Current.Resources("ColorBrushGray5") = New SolidColorBrush(ColorGray5)
            Application.Current.Resources("ColorBrushGray6") = New SolidColorBrush(ColorGray6)
            Application.Current.Resources("ColorBrushGray7") = New SolidColorBrush(ColorGray7)
            Application.Current.Resources("ColorBrushGray8") = New SolidColorBrush(ColorGray8)
            Application.Current.Resources("ColorObjectGray1") = CType(ColorGray1, Color)
            Application.Current.Resources("ColorObjectGray2") = CType(ColorGray2, Color)
            Application.Current.Resources("ColorObjectGray3") = CType(ColorGray3, Color)
            Application.Current.Resources("ColorObjectGray4") = CType(ColorGray4, Color)
            Application.Current.Resources("ColorObjectGray5") = CType(ColorGray5, Color)
            Application.Current.Resources("ColorObjectGray6") = CType(ColorGray6, Color)
            Application.Current.Resources("ColorObjectGray7") = CType(ColorGray7, Color)
            Application.Current.Resources("ColorObjectGray8") = CType(ColorGray8, Color)
            '卡片、输入框、侧栏等表面色
            Application.Current.Resources("ColorBrushCard") = New SolidColorBrush(ColorCard)
            Application.Current.Resources("ColorBrushLauncherHide") = New SolidColorBrush(If(UseDark, New MyColor(204, 30, 30, 30), New MyColor(221, 221, 221, 221)))
            Application.Current.Resources("ColorBrushHalfWhite") = New SolidColorBrush(ColorHalfWhite)
            Application.Current.Resources("ColorBrushSemiWhite") = New SolidColorBrush(ColorSemiWhite)
            Application.Current.Resources("ColorBrushBackgroundTransparentSidebar") = New SolidColorBrush(ColorSidebar)
            '卡片投影：深色模式下用黑色阴影
            Application.Current.Resources("ColorObjectShadow") = CType(If(UseDark, New MyColor(64, 0, 0, 0), Color1), Color)
            ThemeRefreshMain()
        Catch ex As Exception
            Logger.Error(ex, "刷新主题颜色失败", LogBehavior.Toast)
        End Try
    End Sub
    Public Sub ThemeRefreshMain()
        RunInUi(
        Sub()
            If Not FrmMain.IsLoaded Then Return
            '顶部条背景
            Dim Brush = New LinearGradientBrush With {.EndPoint = New Point(1, 0), .StartPoint = New Point(0, 0)}
            Dim Deltas = ColorHueTopbarDelta.Switch(Function(d) New Integer() {-d, 0, d}, Function(d) d)
            Dim TopbarLight As Double = If(IsDarkMode, 30, 48 + ColorLightAdjust)
            Dim TopbarLightMid As Double = If(IsDarkMode, 36, 54 + ColorLightAdjust)
            Brush.GradientStops.Add(New GradientStop With {.Offset = 0, .Color = New MyColor().FromHSL2(ColorHue + Deltas(0), ColorSat, TopbarLight)})
            Brush.GradientStops.Add(New GradientStop With {.Offset = 0.5, .Color = New MyColor().FromHSL2(ColorHue + Deltas(1), ColorSat, TopbarLightMid)})
            Brush.GradientStops.Add(New GradientStop With {.Offset = 1, .Color = New MyColor().FromHSL2(ColorHue + Deltas(2), ColorSat, TopbarLight)})
            FrmMain.PanTitle.Background = Brush
            FrmMain.PanTitle.Background.Freeze()
            '主页面背景
            If IsDarkMode Then
                Brush = New LinearGradientBrush With {.EndPoint = New Point(0.1, 1), .StartPoint = New Point(0.9, 0)}
                Brush.GradientStops.Add(New GradientStop With {.Offset = -0.1, .Color = New MyColor().FromHSL2(ColorHue - 15, ColorSat * 0.3, 12)})
                Brush.GradientStops.Add(New GradientStop With {.Offset = 0.4, .Color = New MyColor().FromHSL2(ColorHue, ColorSat * 0.28, 16)})
                Brush.GradientStops.Add(New GradientStop With {.Offset = 1.1, .Color = New MyColor().FromHSL2(ColorHue + 15, ColorSat * 0.3, 12)})
                FrmMain.PanForm.Background = Brush
            ElseIf Settings.Get(Of Boolean)("UiBackgroundColorful") Then
                Brush = New LinearGradientBrush With {.EndPoint = New Point(0.1, 1), .StartPoint = New Point(0.9, 0)}
                Brush.GradientStops.Add(New GradientStop With {.Offset = -0.1, .Color = New MyColor().FromHSL2(ColorHue - 15, ColorSat * 0.8, 91)})
                Brush.GradientStops.Add(New GradientStop With {.Offset = 0.4, .Color = New MyColor().FromHSL2(ColorHue, ColorSat * 0.8, 91)})
                Brush.GradientStops.Add(New GradientStop With {.Offset = 1.1, .Color = New MyColor().FromHSL2(ColorHue + 15, ColorSat * 0.8, 91)})
                FrmMain.PanForm.Background = Brush
            Else
                FrmMain.PanForm.Background = New MyColor(245, 245, 245)
            End If
            FrmMain.PanForm.Background.Freeze()
        End Sub)
    End Sub
    Friend Sub ThemeCheckAll(EffectSetup As Boolean)
    End Sub
    Friend Function ThemeCheckOne(Id As Integer) As Boolean
        Return True
    End Function
    Friend Function ThemeUnlock(Id As Integer, Optional ShowDoubleHint As Boolean = True, Optional UnlockHint As String = Nothing) As Boolean
        Return False
    End Function

#End Region

#Region "更新"

    ''' <summary>是否正在检查更新（防止连点重复触发）。</summary>
    Private _updateChecking As Boolean = False

    Friend Sub UpdateCheckByButton()
        If _updateChecking Then Return
        _updateChecking = True
        Try
            '和原版 PCL2 一致：发现新版本直接在后台下载、替换并重启，不弹更新窗口
            ModUpdate.AutoUpdateAsync(True)
        Catch ex As Exception
            Hint("❌ 更新检测失败：" & ex.Message)
        Finally
            _updateChecking = False
        End Try
    End Sub

    Public Class UpdateInfo
        Public Property VersionCode As Integer
        Public Property VersionName As String
        Public Property DownloadUrl As String
        Public Property UpdateLog As String
        Public Property IsForce As Boolean
    End Class


    ''' <summary>是否正处于“更新后等待重启”的状态。</summary>
    Friend IsUpdateWaitingRestart As Boolean = False

    ''' <summary>
    ''' 重启启动器：先拉起新进程，再结束当前进程。
    ''' </summary>
    Public Sub UpdateRestart(TriggerRestartAndByEnd As Boolean)
        IsUpdateWaitingRestart = False
        If Not TriggerRestartAndByEnd Then Return
        Try
            Dim exePath = Diagnostics.Process.GetCurrentProcess().MainModule.FileName
            Diagnostics.Process.Start(New Diagnostics.ProcessStartInfo(exePath) With {.UseShellExecute = True})
        Catch ex As Exception
            Logger.Error(ex, "重启启动器失败")
        End Try
        Environment.Exit(0)
    End Sub

    ''' <summary>
    ''' 等待旧进程退出后，用 NewFileName 覆盖 OldFileName 完成原地更新。
    ''' 对应 --update &lt;旧进程 PID&gt; &lt;旧文件&gt; &lt;新文件&gt; &lt;是否重启&gt; 的启动流程。
    ''' </summary>
    Public Sub UpdateReplace(ProcessId As Integer, OldFileName As String, NewFileName As String, TriggerRestart As Boolean)
        '1. 等待旧进程退出，否则文件被占用无法替换
        If ProcessId > 0 Then
            Try
                Dim oldProcess = Diagnostics.Process.GetProcessById(ProcessId)
                If oldProcess IsNot Nothing AndAlso Not oldProcess.HasExited Then oldProcess.WaitForExit(1000 * 60 * 5)
            Catch
                '旧进程已经不在了，属于正常情况
            End Try
        End If
        '2. 备份旧文件（正在运行的 exe 允许改名），再复制新文件覆盖
        Dim backupPath = OldFileName & ".old"
        Try
            If IO.File.Exists(OldFileName) Then
                If IO.File.Exists(backupPath) Then IO.File.Delete(backupPath)
                IO.File.Move(OldFileName, backupPath)
            End If
            IO.File.Copy(NewFileName, OldFileName, True)
        Catch ex As Exception
            '失败回滚，避免启动器把自己弄丢
            Try
                If Not IO.File.Exists(OldFileName) AndAlso IO.File.Exists(backupPath) Then IO.File.Move(backupPath, OldFileName)
            Catch
            End Try
            Logger.Error(ex, "应用启动器更新失败")
            Return
        End Try
        '3. 需要时重启新版本
        If TriggerRestart Then
            Try
                Diagnostics.Process.Start(New Diagnostics.ProcessStartInfo(OldFileName) With {.UseShellExecute = True})
            Catch ex As Exception
                Logger.Error(ex, "更新完成后重启失败")
            End Try
        End If
    End Sub

    ''' <summary>
    ''' 确保 PathTemp/Latest.exe 是最新正式版的 PCL，它会被用于整合包打包。
    ''' 如果不是，则下载一个。
    ''' </summary>
    Friend Sub DownloadLatestPCL(Optional LoaderToSyncProgress As LoaderBase = Nothing)
        '注意：如果要自行实现这个功能，请换用另一个文件路径，以免与官方版本冲突
    End Sub

#End Region

#Region "联网配置"

    ''' <summary>
    ''' 联网获取的配置信息。
    ''' 若获取失败或仍在获取中，可能为 Nothing。
    ''' </summary>
    Public ServerConfig As JObject

    Public ServerLoader As New LoaderTask(Of Integer, Integer)("PCL 配置更新", Sub() Logger.Info("该版本中不包含更新通知功能……"), Priority:=ThreadPriority.BelowNormal) With
        {.ReloadTimeout = 1000 * 60 * 60} '超时 1 小时

#End Region

#Region "赞助等级"

    Public ReadOnly Property CurrentRank As DonationRank
        Get
            Return DonationRank.None
        End Get
    End Property

    Public Sub InputPotatoCode(IsUpdating As Boolean)
    End Sub
    Friend Sub GeneratePotatoCode()
    End Sub

    ''' <summary>
    ''' 获取设备识别码。
    ''' </summary>
    Friend Function GetIdentify() As String
        Return "0000-0000-0000-0000"
    End Function

#End Region

End Module

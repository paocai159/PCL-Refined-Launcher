Public Class PageOtherTest

    Private Shadows IsLoaded As Boolean = False
    Private _downloading As Boolean = False
    Private _updatingFileName As Boolean = False
    Private _lastAutoFileName As String = ""

    '默认保存目录
    Private ReadOnly Property DefaultDownloadFolder As String
        Get
            Return Paths.Base & "MyDownload\"
        End Get
    End Property

    Private Sub PageOtherTest_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        '重复加载部分
        PanBack.ScrollToHome()
        '非重复加载部分
        If IsLoaded Then Return
        IsLoaded = True
        TxtFolder.Text = DefaultDownloadFolder
        LabStatus.Text = ""
    End Sub

#Region "输入联动"

    ''' <summary>
    ''' 粘贴或输入下载地址后，自动填上文件名（用户手动改过的不会被覆盖）。
    ''' </summary>
    Private Sub TxtUrl_TextChanged(sender As Object, e As TextChangedEventArgs) Handles TxtUrl.TextChanged
        If _updatingFileName Then Return
        Dim NewName As String = GetFileNameFromUrl(TxtUrl.Text.Trim())
        If NewName = "" Then Return
        Dim Current As String = TxtFileName.Text.Trim()
        If Current <> "" AndAlso Current <> _lastAutoFileName Then Return '用户改过文件名，尊重用户
        _updatingFileName = True
        Try
            TxtFileName.Text = NewName
            _lastAutoFileName = NewName
        Finally
            _updatingFileName = False
        End Try
    End Sub

#End Region

#Region "界面事件"

    Private Sub BtnSelectFolder_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnSelectFolder.Click
        Try
            Dim Folders As List(Of String) = Dialogs.SelectFolder("选择保存文件夹", False, TxtFolder.Text)
            If Folders.Any() Then TxtFolder.Text = Folders.First()
        Catch ex As Exception
            Logger.Error(ex, "选择下载保存文件夹失败")
            Hint("选择文件夹失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Private Sub BtnOpenFolder_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnOpenFolder.Click
        Try
            Dim Folder As String = TxtFolder.Text.Trim()
            If Folder = "" Then Folder = DefaultDownloadFolder
            DirectoryUtils.Create(Folder)
            Global.System.Diagnostics.Process.Start("explorer.exe", """" & Folder & """")
        Catch ex As Exception
            Logger.Error(ex, "打开下载文件夹失败")
            Hint("打开文件夹失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Private Sub BtnStart_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnStart.Click
        If _downloading Then Return
        '读取输入
        Dim Url As String = TxtUrl.Text.Trim()
        If Url = "" Then
            Hint("请输入下载地址！", HintType.Red)
            TxtUrl.Focus()
            Return
        End If
        If Not Url.StartsWithF("http://", True) AndAlso Not Url.StartsWithF("https://", True) Then
            Hint("下载地址必须以 http:// 或 https:// 开头！", HintType.Red)
            TxtUrl.Focus()
            Return
        End If
        Dim Folder As String = TxtFolder.Text.Trim()
        If Folder = "" Then Folder = DefaultDownloadFolder
        Dim FileName As String = TxtFileName.Text.Trim()
        If FileName = "" Then FileName = GetFileNameFromUrl(Url)
        If FileName = "" Then
            Hint("无法从下载地址推断文件名，请手动输入！", HintType.Red)
            TxtFileName.Focus()
            Return
        End If
        Dim TargetPath As String = PathUtils.AddSlashSuffix(Folder) & FileName
        If FileUtils.Exists(TargetPath) Then
            If MyMsgBox("该文件已存在，是否覆盖？" & vbCrLf & TargetPath, "确认覆盖", "覆盖", "取消") <> 1 Then Return
        End If
        '开始下载
        StartDownload(Url, TargetPath)
    End Sub

#End Region

#Region "下载核心"

    ''' <summary>
    ''' 从 Url 推断文件名。
    ''' </summary>
    Private Shared Function GetFileNameFromUrl(Url As String) As String
        Try
            If Url = "" Then Return ""
            Dim PureUrl As String = Url.Split("?"c)(0).Split("#"c)(0).TrimEnd("/"c)
            Dim Name As String = PureUrl.Substring(PureUrl.LastIndexOf("/"c) + 1)
            If Name = "" Then Return ""
            Name = Uri.UnescapeDataString(Name).Trim()
            If Name = "" Then Return ""
            '清理非法字符
            For Each c As Char In System.IO.Path.GetInvalidFileNameChars()
                Name = Name.Replace(c, "_"c)
            Next
            Return Name
        Catch ex As Exception
            Logger.Warn(ex, "从下载地址推断文件名失败")
            Return ""
        End Try
    End Function

    ''' <summary>
    ''' 用 PCL 的多线程下载引擎下载文件，并以「任务管理」任务的形式加入任务栏（右下角圆标可查看进度）。
    ''' </summary>
    Private Sub StartDownload(Url As String, TargetPath As String)
        _downloading = True
        BtnStart.IsEnabled = False
        BtnStart.Text = "下载中…"
        LabStatus.Text = "正在下载，点击右下角的圆形进度标可以打开任务管理查看详情"
        Dim FileTask As New NetFile({Url}, TargetPath)
        Dim DownloadLoader As New LoaderDownload($"文件下载 {GetUuid()}#", New List(Of NetFile) From {FileTask})
        Dim TaskLoader As New LoaderCombo(Of Integer)("下载文件 " & IO.Path.GetFileName(TargetPath), New List(Of LoaderBase) From {DownloadLoader})
        LoaderTaskbarAdd(TaskLoader)
        Dim TimeWatch As New Stopwatch()
        TimeWatch.Start()
        RunInNewThread(
            Sub()
                Dim IsSuccess As Boolean = False
                Dim FailMessage As String = ""
                Try
                    Logger.Info($"高速下载器：开始下载 {Url} → {TargetPath}")
                    TaskLoader.WaitForExit()
                    If TaskLoader.State = LoadState.Finished Then
                        IsSuccess = True
                    ElseIf TaskLoader.Error IsNot Nothing Then
                        Throw TaskLoader.Error
                    Else
                        Throw New Exception("下载已中断")
                    End If
                Catch ex As Exception
                    FailMessage = ex.Message
                    Logger.Error(ex, $"高速下载器：下载文件失败（{Url}）")
                End Try
                TimeWatch.Stop()
                Dim Size As Long = 0
                Try
                    If FileUtils.Exists(TargetPath) Then Size = New FileInfo(TargetPath).Length
                Catch
                    '忽略
                End Try
                RunInUi(
                    Sub()
                        _downloading = False
                        BtnStart.IsEnabled = True
                        BtnStart.Text = "开始下载"
                        If IsSuccess Then
                            LabStatus.Text = $"下载完成（{FormatSize(Size)}，耗时 {TimeWatch.Elapsed.TotalSeconds:0.0} 秒）"
                            Hint("文件下载完成！", HintType.Green)
                        Else
                            LabStatus.Text = "下载失败"
                            Hint("下载失败：" & FailMessage, HintType.Red)
                        End If
                    End Sub)
            End Sub, "DownloadCustomFile")
    End Sub

#End Region

#Region "供自定义事件调用（兼容保留）"

    ''' <summary>
    ''' 通过自定义事件直接下载文件（不经过界面）。
    ''' </summary>
    Public Shared Sub StartCustomDownload(Url As String, FileName As String, Optional Folder As String = Nothing)
        If String.IsNullOrWhiteSpace(Url) Then
            Hint("下载地址为空！", HintType.Red)
            Return
        End If
        If String.IsNullOrWhiteSpace(FileName) Then FileName = "download.bin"
        If String.IsNullOrWhiteSpace(Folder) Then Folder = Paths.Base & "MyDownload\"
        Dim TargetPath As String = PathUtils.AddSlashSuffix(Folder) & FileName
        Hint("开始下载：" & FileName)
        RunInNewThread(
            Sub()
                Try
                    Logger.Info($"高速下载器（自定义事件）：开始下载 {Url} → {TargetPath}")
                    NetDownloadByLoader(Url, TargetPath)
                    Hint("下载完成：" & FileName, HintType.Green)
                Catch ex As Exception
                    Logger.Error(ex, $"高速下载器（自定义事件）：下载失败（{Url}）")
                    Hint("下载失败：" & ex.Message, HintType.Red)
                End Try
            End Sub, "DownloadCustomFile")
    End Sub

    Public Shared Sub Jrrp()
        '兼容旧版自定义事件，占位
    End Sub

    Public Shared Sub RubbishClear()
        '兼容旧版自定义事件，占位
    End Sub

    Public Shared Sub MemoryOptimize(ShowHint As Boolean)
        MemoryOptimizeInternal(ShowHint)
    End Sub

    Public Shared Sub MemoryOptimizeInternal(ShowHint As Boolean)
        Try
            GC.Collect()
            GC.WaitForPendingFinalizers()
            If ShowHint Then Hint("内存整理完成！", HintType.Green)
        Catch ex As Exception
            If ShowHint Then Hint("内存整理失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Public Shared Function GetRandomCave() As String
        Return "示例文本 www.meloong.com"
    End Function

    Public Shared Function GetRandomHint() As String
        Return "示例文本 www.meloong.com"
    End Function

    Public Shared Function GetRandomPresetHint() As String
        Return "示例文本 www.meloong.com"
    End Function

#End Region

End Class

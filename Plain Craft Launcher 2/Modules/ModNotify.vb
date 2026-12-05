''' <summary>
''' 把消息通过 Windows 自带通知（Toast）弹出来，例如“更新包下载完成”“更新完成”。
''' 实现方式：注册 AppUserModelId（注册表 + 进程 AUMID）后调用 WinRT 的 ToastNotificationManager。
''' 如果系统不支持（Win7/精简版）或调用失败，自动降级为托盘气泡通知。
''' </summary>
Public Module ModNotify

    ''' <summary>本程序的 AppUserModelId，注册表与 Toast 都用它。</summary>
    Public Const AppId As String = "PCLRefinedLauncher"

    Private _aumidApplied As Boolean = False
    Private _registryTried As Boolean = False
    Private _balloon As System.Windows.Forms.NotifyIcon = Nothing

    <Runtime.InteropServices.DllImport("shell32.dll", CharSet:=Runtime.InteropServices.CharSet.Unicode)>
    Private Function SetCurrentProcessExplicitAppUserModelID(appId As String) As Integer
    End Function

    ''' <summary>
    ''' 启动时预先注册通知身份（AUMID + 开始菜单快捷方式），
    ''' 这样第一条通知弹出时 Windows 就认得图标，不会出现「第一次没图标」。
    ''' </summary>
    Public Sub EnsureReady()
        Try
            EnsureAppUserModelId()
        Catch
        End Try
    End Sub

    ''' <summary>
    ''' 弹出一条 Windows 通知。
    ''' </summary>
    ''' <param name="title">通知标题（第一行）。</param>
    ''' <param name="message">通知正文（第二行）。</param>
    Public Sub Notify(title As String, message As String)
        If String.IsNullOrWhiteSpace(title) Then title = "PCL Refined Launcher"
        If message Is Nothing Then message = ""
        Try
            If ShowToast(title, message) Then Return
        Catch ex As Exception
            Try
                Logger.Warn(ex, "发送 Windows 通知失败，改用托盘气泡")
            Catch
            End Try
        End Try
        Try
            ShowBalloon(title, message)
        Catch ex As Exception
            Try
                Logger.Warn(ex, "发送托盘气泡通知失败")
            Catch
            End Try
        End Try
    End Sub

    ''' <summary>按“更新包下载完成”的统一格式发通知。</summary>
    Public Sub NotifyDownloaded(version As String)
        Notify("更新包下载完成", "版本 " & version & " 已下载并校验完成，正在替换启动器…")
    End Sub

    ''' <summary>按“更新完成”的统一格式发通知。</summary>
    Public Sub NotifyUpdated(version As String)
        If String.IsNullOrWhiteSpace(version) Then
            Notify("更新完成", "启动器已更新到新版本，欢迎使用！")
        Else
            Notify("更新完成", "已更新至 " & version & "，欢迎使用！")
        End If
    End Sub

#Region "WinRT Toast"

    Private Function ShowToast(title As String, message As String) As Boolean
        EnsureAppUserModelId()

        Dim docType = Type.GetType("Windows.Data.Xml.Dom.XmlDocument, Windows.Data.Xml.Dom, ContentType=WindowsRuntime", False)
        Dim managerType = Type.GetType("Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType=WindowsRuntime", False)
        Dim toastType = Type.GetType("Windows.UI.Notifications.ToastNotification, Windows.UI.Notifications, ContentType=WindowsRuntime", False)
        If docType Is Nothing OrElse managerType Is Nothing OrElse toastType Is Nothing Then Return False

        Dim xml As String =
            "<toast duration=""short""><visual><binding template=""ToastGeneric"">" &
            "<text>" & EscapeXml(title) & "</text>" &
            "<text>" & EscapeXml(message) & "</text>" &
            "</binding></visual></toast>"

        Dim doc = Activator.CreateInstance(docType)
        docType.GetMethod("LoadXml").Invoke(doc, New Object() {xml})
        Dim toast = Activator.CreateInstance(toastType, New Object() {doc})

        Dim createMethod = managerType.GetMethod("CreateToastNotifier", New Type() {GetType(String)})
        If createMethod Is Nothing Then Return False
        Dim notifier = createMethod.Invoke(Nothing, New Object() {AppId})
        If notifier Is Nothing Then Return False

        Dim showMethod = notifier.GetType().GetMethod("Show")
        If showMethod Is Nothing Then Return False
        showMethod.Invoke(notifier, New Object() {toast})
        Return True
    End Function

    ''' <summary>注册 AppUserModelId（只需一次），让 Windows 认识这个发送者。</summary>
    Private Sub EnsureAppUserModelId()
        If Not _aumidApplied Then
            _aumidApplied = True
            Try
                SetCurrentProcessExplicitAppUserModelID(AppId)
            Catch
            End Try
        End If
        If _registryTried Then Return
        _registryTried = True
        Try
            Dim exePath As String = ""
            Try
                exePath = ModUpdate.ExePath
            Catch
            End Try
            Using key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey("Software\Classes\AppUserModelId\" & AppId)
                If key IsNot Nothing Then
                    key.SetValue("DisplayName", "PCL Refined Launcher", Microsoft.Win32.RegistryValueKind.String)
                    If Not String.IsNullOrWhiteSpace(exePath) Then
                        key.SetValue("IconUri", exePath, Microsoft.Win32.RegistryValueKind.String)
                    End If
                    key.SetValue("ShowInSettings", 1, Microsoft.Win32.RegistryValueKind.DWord)
                End If
            End Using
        Catch
        End Try
        EnsureStartMenuShortcut()
    End Sub

    Private _shortcutTried As Boolean = False

    ''' <summary>
    ''' Windows 只有认得这个程序的身份，才会在通知左上角「启动器名字」左边显示启动器图标。
    ''' 在开始菜单放一个快捷方式即可（不用写 AppUserModelId 属性，按目标程序关联）。
    ''' </summary>
    Private Sub EnsureStartMenuShortcut()
        If _shortcutTried Then Return
        _shortcutTried = True
        Try
            Dim exePath As String = ModUpdate.ExePath
            If String.IsNullOrWhiteSpace(exePath) OrElse Not IO.File.Exists(exePath) Then Return
            Dim programs As String = Environment.GetFolderPath(Environment.SpecialFolder.Programs)
            If String.IsNullOrWhiteSpace(programs) Then Return
            Dim lnk As String = IO.Path.Combine(programs, "PCL Refined Launcher.lnk")
            If IO.File.Exists(lnk) Then Return
            Dim shell As Object = Interaction.CreateObject("WScript.Shell")
            Dim shortcut As Object = shell.CreateShortcut(lnk)
            shortcut.TargetPath = exePath
            shortcut.IconLocation = exePath & ",0"
            shortcut.WorkingDirectory = IO.Path.GetDirectoryName(exePath)
            shortcut.Description = "PCL Refined Launcher"
            shortcut.Save()
        Catch ex As Exception
            ' 快捷方式创建失败不影响通知本身
        End Try
    End Sub

    Private Function EscapeXml(text As String) As String
        If text Is Nothing Then Return ""
        Return text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("""", "&quot;").Replace("'", "&apos;")
    End Function

#End Region

#Region "托盘气泡（降级方案）"

    Private Sub ShowBalloon(title As String, message As String)
        If _balloon Is Nothing Then
            _balloon = New System.Windows.Forms.NotifyIcon()
            Try
                _balloon.Icon = Global.System.Drawing.Icon.ExtractAssociatedIcon(ModUpdate.ExePath)
            Catch
            End Try
            If _balloon.Icon Is Nothing Then
                _balloon.Icon = Global.System.Drawing.SystemIcons.Information
            End If
            _balloon.Text = "PCL Refined Launcher"
            _balloon.Visible = True
        End If
        _balloon.ShowBalloonTip(6000, title, message, System.Windows.Forms.ToolTipIcon.Info)
    End Sub

#End Region

End Module

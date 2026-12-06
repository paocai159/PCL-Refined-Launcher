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
        'XmlDocument.LoadXml 有多个重载，必须指明参数类型，否则 GetMethod 会抛 AmbiguousMatchException
        Dim loadMethod = docType.GetMethod("LoadXml", New Type() {GetType(String)})
        If loadMethod Is Nothing Then Return False
        loadMethod.Invoke(doc, New Object() {xml})
        Dim toast = Activator.CreateInstance(toastType, New Object() {doc})

        Dim createMethod = managerType.GetMethod("CreateToastNotifier", New Type() {GetType(String)})
        If createMethod Is Nothing Then Return False
        Dim notifier = createMethod.Invoke(Nothing, New Object() {AppId})
        If notifier Is Nothing Then Return False

        'ToastNotifier.Show 也可能有多个重载，按「一个参数」挑
        Dim showMethod As Reflection.MethodInfo = Nothing
        For Each method As Reflection.MethodInfo In notifier.GetType().GetMethods()
            If method.Name = "Show" AndAlso method.GetParameters().Length = 1 Then
                showMethod = method
                Exit For
            End If
        Next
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
            'IconUri 只认图片文件（ico/png），写 exe 路径会让通知图标变成空白方块
            Dim iconFile As String = GetIconFile()
            Using key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey("Software\Classes\AppUserModelId\" & AppId)
                If key IsNot Nothing Then
                    key.SetValue("DisplayName", "PCL Refined Launcher", Microsoft.Win32.RegistryValueKind.String)
                    If Not String.IsNullOrWhiteSpace(iconFile) Then
                        key.SetValue("IconUri", iconFile, Microsoft.Win32.RegistryValueKind.String)
                    End If
                    key.SetValue("ShowInSettings", 1, Microsoft.Win32.RegistryValueKind.DWord)
                End If
            End Using
        Catch
        End Try
        EnsureStartMenuShortcut()
    End Sub

    Private _shortcutTried As Boolean = False

    Private _iconFile As String = Nothing

    ''' <summary>
    ''' 准备一份 .ico 文件给通知用（注册表 IconUri 与快捷方式图标只能指向图片文件，指向 exe 会变成空白方块）。
    ''' 优先用程序内嵌的原始 Images\icon.ico（颜色与启动器图标一致），取不到再从 exe 里抽。
    ''' </summary>
    Private Function GetIconFile() As String
        If _iconFile IsNot Nothing Then Return _iconFile
        Try
            Dim folder As String = IO.Path.Combine(IO.Path.GetTempPath(), "PCL")
            IO.Directory.CreateDirectory(folder)
            Dim icoPath As String = IO.Path.Combine(folder, "notify-icon.ico")
            Try
                Dim resource As Global.System.Windows.Resources.StreamResourceInfo =
                    Global.System.Windows.Application.GetResourceStream(New Uri("pack://application:,,,/Images/icon.ico"))
                If resource IsNot Nothing Then
                    Using output As New IO.FileStream(icoPath, IO.FileMode.Create, IO.FileAccess.Write)
                        resource.Stream.CopyTo(output)
                    End Using
                    _iconFile = icoPath
                    Return icoPath
                End If
            Catch
            End Try
            Dim exePath As String = ModUpdate.ExePath
            If String.IsNullOrWhiteSpace(exePath) OrElse Not IO.File.Exists(exePath) Then Return Nothing
            Using icon As Global.System.Drawing.Icon = Global.System.Drawing.Icon.ExtractAssociatedIcon(exePath)
                If icon Is Nothing Then Return Nothing
                Using output As New IO.FileStream(icoPath, IO.FileMode.Create, IO.FileAccess.Write)
                    icon.Save(output)
                End Using
            End Using
            _iconFile = icoPath
            Return icoPath
        Catch ex As Exception
            Return Nothing
        End Try
    End Function

    ''' <summary>
    ''' Windows 只有认得这个程序的身份，才会在通知左上角「启动器名字」左边显示启动器图标。
    ''' 做法：在开始菜单放一个指向本 exe 的快捷方式，并给它写上 AppUserModelID 属性（PKEY_AppUserModel_ID），
    ''' 这样 AUMID → 快捷方式 → 目标 exe 图标 的关联才成立。
    ''' </summary>
    Private Sub EnsureStartMenuShortcut()
        If _shortcutTried Then Return
        _shortcutTried = True
        Try
            Dim exePath As String = ModUpdate.ExePath
            If String.IsNullOrWhiteSpace(exePath) OrElse Not IO.File.Exists(exePath) Then Return
            Dim programs As String = Environment.GetFolderPath(Environment.SpecialFolder.Programs)
            If String.IsNullOrWhiteSpace(programs) Then Return
            '清理历史遗留的试验/旧名快捷方式，避免开始菜单与任务栏里出现两个「PCL Refined Launcher」
            For Each legacyName As String In {"PCLRL Toast Test.lnk", "PCLToastTest.lnk", "PCL Refined Launcher Toast Test.lnk"}
                Try
                    Dim legacyPath As String = IO.Path.Combine(programs, legacyName)
                    If IO.File.Exists(legacyPath) Then IO.File.Delete(legacyPath)
                Catch
                End Try
            Next
            Dim lnk As String = IO.Path.Combine(programs, "PCL Refined Launcher.lnk")
            Dim shell As Object = Interaction.CreateObject("WScript.Shell")
            Dim shortcut As Object = shell.CreateShortcut(lnk)
            'exe 可能被改名或移动（例如更新后换成 PCL Refined Launcher.exe），每次启动都把目标校正到当前 exe，
            '否则旧快捷方式指向已删除的文件，通知左上角就没有启动器图标
            shortcut.TargetPath = exePath
            '快捷方式图标（任务栏/开始菜单显示的就是这个）直接用 exe 内嵌的原始图标，颜色与原版一致
            shortcut.IconLocation = exePath & ",0"
            shortcut.WorkingDirectory = IO.Path.GetDirectoryName(exePath)
            shortcut.Description = "PCL Refined Launcher"
            shortcut.Save()
            SetShortcutAppUserModelId(lnk, AppId)
        Catch ex As Exception
            ' 快捷方式创建失败不影响通知本身
        End Try
    End Sub

#Region "快捷方式 AUMID 属性"

    <Runtime.InteropServices.StructLayout(Runtime.InteropServices.LayoutKind.Sequential)>
    Private Structure PropertyKey
        Public FormatId As Guid
        Public PropertyId As UInteger
    End Structure

    <Runtime.InteropServices.StructLayout(Runtime.InteropServices.LayoutKind.Explicit)>
    Private Structure PropVariant
        <Runtime.InteropServices.FieldOffset(0)> Public VarType As UShort
        <Runtime.InteropServices.FieldOffset(8)> Public PointerValue As IntPtr
    End Structure

    <Runtime.InteropServices.ComImport,
     Runtime.InteropServices.InterfaceType(Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown),
     Runtime.InteropServices.Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")>
    Private Interface IPropertyStore
        Sub GetCount(ByRef propertyCount As UInteger)
        Sub GetAt(index As UInteger, ByRef key As PropertyKey)
        Sub GetValue(ByRef key As PropertyKey, ByRef value As PropVariant)
        Sub SetValue(ByRef key As PropertyKey, ByRef value As PropVariant)
        Sub Commit()
    End Interface

    <Runtime.InteropServices.DllImport("shell32.dll", CharSet:=Runtime.InteropServices.CharSet.Unicode)>
    Private Function SHGetPropertyStoreFromParsingName(
        fileName As String, bindContext As IntPtr, flags As UInteger,
        ByRef iid As Guid, <Runtime.InteropServices.Out> ByRef propertyStore As IPropertyStore) As Integer
    End Function

    ''' <summary>给 .lnk 写入 PKEY_AppUserModel_ID（{9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3}, 5）。</summary>
    Private Sub SetShortcutAppUserModelId(lnkPath As String, appId As String)
        Try
            Dim store As IPropertyStore = Nothing
            Dim iid As Guid = GetType(IPropertyStore).GUID
            'GPS_READWRITE = 2
            If SHGetPropertyStoreFromParsingName(lnkPath, IntPtr.Zero, 2UI, iid, store) <> 0 OrElse store Is Nothing Then Return
            Dim key As New PropertyKey With {
                .FormatId = New Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),
                .PropertyId = 5UI
            }
            Dim value As New PropVariant With {
                .VarType = 31US, 'VT_LPWSTR
                .PointerValue = Runtime.InteropServices.Marshal.StringToCoTaskMemUni(appId)
            }
            Try
                store.SetValue(key, value)
                store.Commit()
            Finally
                Runtime.InteropServices.Marshal.FreeCoTaskMem(value.PointerValue)
                Runtime.InteropServices.Marshal.ReleaseComObject(store)
            End Try
        Catch
            ' 属性写入失败时退化为「按目标程序关联」，仍然可能显示图标
        End Try
    End Sub

#End Region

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

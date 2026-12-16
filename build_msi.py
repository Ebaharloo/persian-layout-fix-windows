import msilib, msilib.schema, msilib.sequence, os, uuid

base = r"E:\Users\e.baharloo\Documents\deepseek-harness\default-workspace\windows-layout-fix"
src = os.path.join(base, r"bin\Release\net6.0-windows\win-x64\publish")
msi_path = os.path.join(base, "PersianLayoutFix-Setup.msi")

product_name = "Persian Layout Fix"
manufacturer = "Ebaharloo"
version = "1.0.0"
upgrade_code = "{2F3F9D64-4C5B-4A78-9F1A-5A6D2D7A1111}"
product_code = msilib.gen_uuid()

db = msilib.init_database(msi_path, msilib.schema, product_name, product_code, version, manufacturer)
msilib.add_tables(db, msilib.sequence)

db.OpenView("INSERT INTO Property(Property, Value) VALUES ('UpgradeCode', '%s')" % upgrade_code).Execute(None)
db.OpenView("INSERT INTO Property(Property, Value) VALUES ('ARPNOREPAIR', '1')").Execute(None)
db.OpenView("INSERT INTO Property(Property, Value) VALUES ('ARPNOMODIFY', '1')").Execute(None)
db.OpenView("INSERT INTO Property(Property, Value) VALUES ('ALLUSERS', '2')").Execute(None)
db.OpenView("INSERT INTO Property(Property, Value) VALUES ('MSIINSTALLPERUSER', '1')").Execute(None)

cab = msilib.CAB('app.cab')
targetdir = msilib.Directory(db, cab, None, 'TARGETDIR', 'TARGETDIR', 'SourceDir')
inst = msilib.Directory(db, cab, targetdir, 'PersianLayoutFix', 'INSTALLDIR', 'PersianLayoutFix')
progmenu = msilib.Directory(db, cab, targetdir, 'ProgramMenuFolder', 'ProgramMenuFolder', '.')
desktop = msilib.Directory(db, cab, targetdir, 'DesktopFolder', 'DesktopFolder', '.')

feature = msilib.Feature(db, 'DefaultFeature', 'Persian Layout Fix', 'Persian Layout Fix application', 1, directory='INSTALLDIR')

exe_path = os.path.join(src, 'PersianLayoutFix.exe')
ico_path = os.path.join(src, 'app.ico')
lic_path = os.path.join(base, 'LICENSE.txt')

inst.start_component('CmpExe', feature, 0, keyfile='PersianLayoutFix.exe')
cab.append(exe_path, 'PersianLayoutFix.exe', None)
msilib.add_data(db, 'File', [('PersianLayoutFix.exe', 'CmpExe', 'PersianLayoutFix.exe', 0, None, None, 512, 1)])

inst.start_component('CmpIcon', feature, 0, keyfile='app.ico')
cab.append(ico_path, 'app.ico', None)
msilib.add_data(db, 'File', [('app.ico', 'CmpIcon', 'app.ico', 0, None, None, 512, 2)])

inst.start_component('CmpLicense', feature, 0, keyfile='LICENSE.txt')
cab.append(lic_path, 'LICENSE.txt', None)
msilib.add_data(db, 'File', [('LICENSE.txt', 'CmpLicense', 'LICENSE.txt', 0, None, None, 512, 3)])

msilib.add_data(db, 'Shortcut', [
    ('ShortcutPM', 'ProgramMenuFolder', 'Persian Layout Fix', 'CmpExe', '[INSTALLDIR]PersianLayoutFix.exe', None, 'Convert selected text between Persian and English keyboard layouts (Ctrl+Shift+`)', None, 'AppIcon', 0, 1, 'INSTALLDIR'),
    ('ShortcutDesktop', 'DesktopFolder', 'Persian Layout Fix', 'CmpExe', '[INSTALLDIR]PersianLayoutFix.exe', None, 'Convert selected text between Persian and English keyboard layouts (Ctrl+Shift+`)', None, 'AppIcon', 0, 1, 'INSTALLDIR'),
])

msilib.add_data(db, 'Icon', [('AppIcon', msilib.Binary(ico_path))])

reg_root = 1
uninstall_key = r'Software\Microsoft\Windows\CurrentVersion\Uninstall\PersianLayoutFix'
msilib.add_data(db, 'Registry', [
    ('RegDispName', reg_root, uninstall_key, 'DisplayName', product_name, 'CmpExe'),
    ('RegPublisher', reg_root, uninstall_key, 'Publisher', manufacturer, 'CmpExe'),
    ('RegVersion', reg_root, uninstall_key, 'DisplayVersion', version, 'CmpExe'),
    ('RegIcon', reg_root, uninstall_key, 'DisplayIcon', '[INSTALLDIR]PersianLayoutFix.exe', 'CmpExe'),
    ('RegUninstall', reg_root, uninstall_key, 'UninstallString', 'msiexec.exe /x [ProductCode]', 'CmpExe'),
    ('RegInstallLoc', reg_root, uninstall_key, 'InstallLocation', '[INSTALLDIR]', 'CmpExe'),
    ('RegNoModify', reg_root, uninstall_key, 'NoModify', '1', 'CmpExe'),
    ('RegNoRepair', reg_root, uninstall_key, 'NoRepair', '1', 'CmpExe'),
])

msilib.add_data(db, 'RemoveFile', [
    ('RmShortcutPM', 'CmpExe', 'Persian Layout Fix.lnk', 'ProgramMenuFolder', 2),
    ('RmShortcutDesk', 'CmpExe', 'Persian Layout Fix.lnk', 'DesktopFolder', 2),
])

cab.commit(db)
db.Commit()
print(msi_path)

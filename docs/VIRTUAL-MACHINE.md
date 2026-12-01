# Virtual Machine <img src="../assets/emblem.png" height="48" align="right" alt="tinnos-debloat"/>

![Platform](https://img.shields.io/badge/platform-VirtualBox-183A61)

<details>
<summary><strong>Index</strong></summary>

- [About](#about)
- [Isolated Deployment](#isolated-deployment)
- [ISO And Virtual Disks](#iso-and-virtual-disks)
- [Portable Backup](#portable-backup)
- [GitHub Storage](#github-storage)

</details>

## About

AtlantisVM is an isolated Windows 11 guest for provisioning validation. The host
runs VirtualBox commands only; execute the debloater inside Windows in the guest.
A VirtualBox snapshot protects the guest baseline before deployment.

## Isolated Deployment

<details>
<summary><strong>Guest workflow</strong></summary>

1. Confirm the VM is registered at its current path and boot Windows.
2. Take a named pre-deployment snapshot.
3. Copy the portable EXE into the guest using VirtualBox Guest Additions.
4. Verify the guest copy's SHA256 against the repository checksum.
5. Run the guest EXE with administrator privileges. Use Audit first, then Deploy.
6. Inspect the exit code, final status and pending reboot/profile actions.
7. Reboot the guest when required and validate the resulting state.

```powershell
# Run INSIDE the guest, from an elevated terminal.
.\tinnos-debloat.exe --mode Audit
.\tinnos-debloat.exe --mode Deploy
```

Deploy uses the embedded defaults unless a validated configuration is supplied.
Never point a host PowerShell session at Invoke-Provisioning.ps1 to test the VM.

</details>

## ISO And Virtual Disks

<details>
<summary><strong>What must be preserved</strong></summary>

An installed guest boots from its virtual hard disk and does not need the Windows
installation ISO for ordinary use. Keep installation media separately if you need
to reinstall or repair Windows. A mounted application VISO is optional media, not
the installed operating system.

The `.vbox` file contains configuration, not the Windows installation. A native
copy must retain its referenced virtual disks, the complete snapshot disk chain,
EFI/NVRAM and TPM state where present. Do not delete a parent VDI after taking a
snapshot. Saved-state files are not a substitute for a shut-down backup.

</details>

## Portable Backup

<details>
<summary><strong>Export and import</strong></summary>

Shut Windows down normally, then export the current VM to an OVA. Keep the native
snapshot folder separately if you also need historical snapshots: an appliance
export is not a backup of every snapshot. Test an import before relying on it.

```powershell
$VBox = 'C:\Program Files\Oracle\VirtualBox\VBoxManage.exe'
& $VBox export AtlantisVM --output 'D:\VM-Backups\AtlantisVM.ova' --options manifest
Get-FileHash 'D:\VM-Backups\AtlantisVM.ova' -Algorithm SHA256
& $VBox import 'D:\VM-Backups\AtlantisVM.ova' --vsys 0 --vmname AtlantisVM-Restored
```

Verify EFI/TPM settings and Windows boot after import; Windows/software activation
and Guest Additions should be checked on the destination host.

</details>

## GitHub Storage

<details>
<summary><strong>Repository and large artifacts</strong></summary>

Use the private [atlantis-vm repository](https://github.com/vitoriape/atlantis-vm) for documentation, packaging scripts and
checksum manifests. Keep guest credentials, logs, personal files, ISO files and
native VM disks out of ordinary Git history. A VM image can contain saved sessions
and guest data even when the repository is private.

GitHub blocks ordinary Git files over 100 MiB. Store a large OVA in suitable binary
storage or split it into release assets within the current account limits. Store
checksums and reconstruction/import instructions with the release. Git LFS has
per-file limits and storage/bandwidth quotas; it is not unlimited VM backup space.

</details>

References: [VirtualBox manual](https://download.virtualbox.org/virtualbox/7.2.0/UserManual.pdf),
[GitHub large files](https://docs.github.com/en/repositories/working-with-files/managing-large-files/about-large-files-on-github).

---

Copyright 2026 tinnos-debloat

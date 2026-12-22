# ClearDesk
Gestor experimental de aplicaciones y almacenamiento para Windows. Busca instalaciones y ejecutables, estima tamaños, revisa cachés reconocidas y ofrece vistas previas, limpieza, restauración, desinstalación e informes. El historial y las preferencias se guardan localmente bajo el nombre de esta edición.

## Compilar
Windows 10/11 con .NET Framework 4.8, Windows PowerShell y Python 3 (solo para generar el icono). Desde PowerShell, en este repositorio:

```powershell
.uild.ps1
.uild\ClearDesk.exe
```

Pruebas sintéticas: `.uild.ps1 -Test`. No necesitan desinstalar aplicaciones reales.

## Seguridad y límites
La limpieza, restauración y desinstalación pueden eliminar datos o programas. Revisa la vista previa, mantén copias de seguridad, selecciona el ámbito mínimo y conserva sesiones y preferencias cuando corresponda. Las mediciones pueden ser parciales; no se garantiza un ahorro concreto. No se fuerza la eliminación de paquetes protegidos del sistema. El historial de operaciones y los reportes pueden revelar rutas privadas: no los publiques.

## Autoría
Proyecto personal de JUR4N (concepto, requisitos, dirección, diseño funcional y validación); código e implementación desarrollados con asistencia de IA mediante ChatGPT. Aplicación experimental e independiente, sin garantía. Véase [NOTICE](NOTICE.md).

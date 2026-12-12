# Blokada wirtualnego pulpitu + rozmów głosowych

Mała aplikacja dla Windows 10/11 działająca w zasobniku systemowym (ikona tarczy obok zegara).

## Co robi

- **Blokuje Win+Ctrl+D**, czyli skrót tworzący nowy pulpit wirtualny.
- **Blokuje Win+Ctrl+S**, czyli skrót funkcji głosowych Windows.
- **Pilnuje liczby pulpitów.** Jeśli ktoś doda pulpit przez Widok zadań (Win+Tab → „Nowy pulpit”), aplikacja od razu go zamyka. Okna z zamykanego pulpitu Windows przenosi na sąsiedni, więc nic nie ginie.
- **Autostart.** Przy pierwszym uruchomieniu dopisuje się do autostartu Windows (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`). Można to wyłączyć w menu.

## Użycie

1. Uruchom `BlokPulpitow.exe`.
2. Kliknij prawym przyciskiem na ikonę tarczy obok zegara:
   - **Blokada aktywna**: chwilowe włączenie lub wyłączenie blokady,
   - **Uruchamiaj przy starcie Windows**: autostart,
   - **Zamknij**.

Jeśli przeniesiesz program do innego folderu, uruchom go raz z nowego miejsca, a ścieżka w autostarcie poprawi się sama.

## Kompilacja

Nie trzeba niczego instalować, bo program korzysta z kompilatora C# wbudowanego w Windows (.NET Framework 4.x). Uruchom:

```
build.bat
```

Powstanie `BlokPulpitow.exe`.

## Ograniczenia

- Gdy aktywne jest okno uruchomione jako administrator, Windows nie pozwala zwykłemu programowi przechwycić klawiszy. Skróty mogą wtedy zadziałać, ale nowy pulpit i tak zostanie zamknięty w niecałą sekundę.
- Zamykanie nadmiarowych pulpitów odbywa się przez skróty Windows (Win+Ctrl+→, Win+Ctrl+F4), więc przez chwilę widać animację przełączania.
- Aplikacja zostawia zawsze tylko jeden pulpit.

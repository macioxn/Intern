> Kopia pliku `06_ASSETY.md` z folderu dokumentacji zespołu na Google Drive, stan na 2026-12-16. Aktualna wersja żyje na Drive.

# 06 — Assety: placeholdery i ich zamienniki

> Spis szarych bloków z `Assets/scenes/map.scene` (stan z commita `5ca5e91` na `bruno/dev`) i propozycje assetów z chmury s&box, które mają je zastąpić.
> Źródło wyszukiwania: narzędzie `find_packages` w edytorze s&box (ta sama baza co sbox.game), 2026-12-16. Nic nie zostało zainstalowane ani podmienione w scenie.

## 1. Zasady (z D-08)

1. **Najpierw Facepunch** (`facepunch.*`): oficjalne, wolno ich używać w grach na platformie.
2. **Potem Rust** (`rust.*`): to też Facepunch. Ogłoszenie [Update 26.06.24](https://sbox.game/news/update-26-06-24/) mówi, że assety Rusta można swobodnie używać w grach i addonach na platformie. Przed publikacją gry warto przeczytać to ogłoszenie jeszcze raz (licencji w pełnym brzmieniu nie sprawdzałem).
3. **Inni autorzy** tylko po sprawdzeniu licencji na stronie paczki. Poly Haven (`polyhaven.*`) to CC0, więc jest bezpieczny. Reszta: „do sprawdzenia”.
4. Czego nie ma, oznaczamy **„dla Bartka”** i zostawiamy szary blok.
5. Przed podmianą każdego modelu: obejrzeć miniaturkę (`asset_thumbnail` po instalacji albo strona na sbox.game) i dopasować skalę. Nazwa paczki nie zawsze mówi, czym jest model.

Legenda statusu: ✅ jest oficjalny · 🟡 tylko Rust / inny autor · ❌ brak → dla Bartka

## 2. Obiekty mechaniki (gameplay)

Te obiekty mają komponenty z kodu Maćka (np. `CoffeeMachine`, `ItemDispenser`, `SupplySpot`). Podmieniamy **tylko model** (komponent `ModelRenderer` na dziecku), nie obiekt z komponentem, i nie ruszamy punktów (`Cup Socket`, `Camera Point`, `Drop Point`).

| Obiekt w scenie | Co to jest teraz | Propozycja | Status |
|---|---|---|---|
| `Coffee Station/Machine` (Body, Head, Nozzle, Drip Tray, Screen Bezel) | 6 bloków | Brak oficjalnego ekspresu. Inni: tylko SCP-294 (`zontax.scp_294`), nie pasuje. | ❌ dla Bartka (model ekspresu z dyszą i tacką w miejscach `Cup Socket`) |
| `Coffee Station/Machine/Stream` | strumień kawy | Zostawić jako blok albo efekt cząsteczkowy | — |
| Kubek (`prefabs/cup.prefab`) | 6 bloków + `Liquid` | `facepunch.coffee_cup` | ✅ (uwaga: prefab ma osobny `Liquid`, który kod pewnie skaluje, zostawić go w środku) |
| Pokrywka (`prefabs/lid.prefab`, `Lid` w kubku) | blok | `facepunch.coffee_cup_lid` | ✅ |
| `Cup Stack` / `Lid Stack` (stosy przy ekspresie) | 2 bloki każdy | Kilka instancji `facepunch.coffee_cup` / `coffee_cup_lid` jedna na drugiej | ✅ |
| `Sugar Jar` | 2 bloki | Brak słoika/cukierniczki FP. Inni: `fpopium.sugar` (do sprawdzenia). | ❌/🟡 |
| Kostka cukru (`prefabs/sugar_cube.prefab`) | blok | Zostawić blok (jest mały i biały, wygląda OK) | — |
| `Milk Jug` (Body, Handle, Spout, Milk Stream) | 4 bloki | Brak dzbanka FP. Najbliżej: `facepunch.mug_01` / `mug_2` / `mug_03` (kubki ceramiczne). Inni: `shadb.milkcarton` (karton mleka, do sprawdzenia). | 🟡 / dla Bartka (dzbanek do spieniania) |
| `Bean Hopper` (Tray, Beans) | 2 bloki | Brak. Inni: `caro.beancup_coffee` (worek kawy, do sprawdzenia) | ❌ dla Bartka |
| `Coffee Station/Trash` | blok | Mały kosz: `facepunch.waste_bin_dev` (wersja dev, sprawdzić wygląd) | 🟡 |
| `Counter` (blat pod ekspresem) | blok | `facepunch.cabinet_a1` / `cabinet_a2` jako szafki + blat z materiałem; albo zostawić blok z materiałem (patrz rozdz. 4) | ✅ |
| `Intern Desk/Desk` + 9 `Coworker Desk/Desk` + biurka 2. piętra | bloki 120×60 | `facepunch.office_desk` (tag office, najwięcej głosów) | ✅ |
| Monitor (`Monitor`, `Monitor Stand`, `Screen`) | bloki | Brak monitora FP. `facepunch.office_screen_01/02` to prawdopodobnie **ścianka działowa**, nie monitor (sprawdzić miniaturkę). Inni: `luke.monitor_basic` (do sprawdzenia). | ❌/🟡. Przy `Intern Desk` zostawić `Screen Panel` (WorldPanel z UI komputera) w tym samym miejscu |
| `Keyboard` | blok | Inni: `luke.office_keyboard`, `ambi.keyboard` (do sprawdzenia) | 🟡 |
| `Mouse` | blok | Inni: `luke.computer_mouse` (do sprawdzenia) | 🟡 |
| `PC Tower` | blok | Rust: `rust.personalcomputerunita`. Inni: `luke.office_pc`. | 🟡 |
| `Chair` (Seat, Back, Pole, Base) | 4 bloki | Brak krzesła biurowego FP. Rust: `rust.chaira`, `rust.chair_a`, `rust.chair_b` (zwykłe krzesła). Inni: `exeros.officechair`, `igrium.swivel_chair` (do sprawdzenia). | 🟡 / dla Bartka (krzesło obrotowe) |
| `Supply Rack` (regał przy biurku stażysty) | 4 słupki + 3 półki | `facepunch.modern_shelving_a1`…`a6` | ✅ (sprawdzić, czy wysokości półek pasują do `Spot 1–4`) |
| `Racks/Rack A–H` (regały magazynu) | 4 słupki + 4 półki każdy | `facepunch.industrial_shelving_01`; Rust: `rust.shelffloorstanding150/300` | ✅ (sprawdzić rozstaw półek względem `Spot A1–A9`; jeśli się nie zgadza, przesunąć sloty albo zostać przy blokach) |
| `Sticker A1…` / `Label A1…` | naklejki + tekst | Zostawić (to oznaczenia gameplayowe) | — |
| `Crate` w `Supply Rack/Spot` | blok + etykieta | `facepunch.storage_box_01` / `storage_box_02`, `facepunch.storage_plastic_box_01` | ✅ |
| Paczka (`prefabs/parcel.prefab`) | 5 bloków (pudło, taśma, naklejki) | `facepunch.cardboard_box` / `cardboardbox02` / `cardboardbox03` (uwaga: tag breakable, wyłączyć rozpadanie) | ✅ (etykiety tekstowe zostawić) |
| `Drop Zone/Pallet` | blok | `facepunch.pallet_dev` (dev, sprawdzić wygląd) | 🟡 |
| `Drop Zone/Loading Door` | blok | `facepunch.metal_door_01a` lub roleta: `facepunch.security_shutter_*` (sprawdzić) | 🟡 |
| `Break Spots/Toilet` (Booth, Door, Sign) | 3 bloki | `facepunch.toilet_a_base` + `toilet_a_tank` + `toilet_a_seat` + `toilet_a_lid`; drzwi `facepunch.wooden_door_01b`; Rust: `rust.toileta` | ✅ |
| `Break Spots/Trash Bin` | blok | `facepunch.blackbin`; duże: `facepunch.metal_wheely_bin` | ✅ |
| `Break Spots/Water Cooler` (Cooler, Bottle) | 2 bloki | Rust: `rust.watercoolera`, `rust.watercoolerb` | 🟡 (Rust, dozwolone) |
| `Break Spots/Printer` (Stand, Printer, Paper) | 3 bloki | Brak FP i Rust. Inni: `prayandplay.compactprinter`, `pcjr.printer` (do sprawdzenia). Stojak: `facepunch.cabinet_a1`. | ❌ dla Bartka (albo inny autor po sprawdzeniu licencji) |

## 3. Wyposażenie mapy (bez mechaniki)

| Obiekt | Propozycja | Status |
|---|---|---|
| `Lobby/Reception Desk Lobby` (lada recepcji) | Rust: `rust.checkindesk`, `rust.checkindeskglass` | 🟡 (Rust) |
| `Furniture/Intern Closet Desk` | `facepunch.wooden_desk_01` (mniejsze, pasuje do „schowka”) | ✅ |
| Lodówka (`Kitchen Fridge Spot`, obiektu jeszcze nie ma) | `facepunch.fridge` | ✅ |
| Stół w kuchni (`Kitchen Table Spot`) | `facepunch.tablerounda`; Rust: `rust.kitchentable` | ✅ |
| Dodatki kuchni | `facepunch.microwave`, `facepunch.toaster`, `facepunch.mug_01/2/03` | ✅ |
| Schody (`Stair Step 1–16`) | Zostawić bloki z materiałem (rozdz. 4); FP ma tylko `industrial_stair_step_a` (przemysłowe) | — |
| Poręcz schodów (`Stair Railing Long/End`) | `facepunch.railing_stairs_a_64` / `_128`, `facepunch.railing`, `railing_end_a_32/64` | ✅ |
| Drzwi do pokoi i stref | `facepunch.wooden_door_01a…01e` + `wooden_door_frame_single_01a` | ✅ |
| Szafy na dokumenty (dekoracja open office) | `facepunch.filing_cabinet_01/02/03`, `facepunch.cabinetb` | ✅ |
| Rośliny | Rust: `rust.pottedplanta`; Poly Haven: `polyhaven.potted_plant_04` (CC0) | 🟡 |
| Kanapa w lobby / strefie przerw | Brak FP. Inni: `smallboxstudio.sofaa`, `luke.minimal_sofa` (do sprawdzenia) | ❌/🟡 |
| Stolik w lobby | `facepunch.coffeetablea` | ✅ |
| Lampka na biurko | Rust: `rust.desklampa` | 🟡 |
| Napis nad drzwiami (`Above … Door`, `Storage Sign`) | Rust: `rust.backlitsignoffice`; wyjście ewakuacyjne `facepunch.fire_exit_light` | 🟡/✅ |
| Kontakt / włącznik | `facepunch.switch` | ✅ |

### Oprawy oświetlenia (dla wątku o dachu i oświetleniu)

Same modele lamp, światło dalej z komponentów `PointLight` / `SpotLight`:
- sufit biura: `facepunch.ceiling_halogen` (halogen podtynkowy) ✅
- kuchnia / lobby: `facepunch.pendant_light` ✅
- ściany korytarza: `facepunch.sconce_wall_light` ✅
- magazyn: `facepunch.bulkhead_light`, `facepunch.industrial_light_fixture` ✅
- brak klasycznej oprawy świetlówkowej 60×60 → dla Bartka (albo `ceiling_halogen` w siatce)

## 4. Materiały na podłogi, ściany i sufity

Teraz wszystkie bloki mają `materials/default.vmat` z kolorem (Tint). Materiał podaje się w `MaterialOverride` na `ModelRenderer` po zainstalowaniu paczki. Wszystkie poniżej to `facepunch.*` (✅).

| Strefa | Podłoga | Ściany | Sufit |
|---|---|---|---|
| Lobby / recepcja | `floor_tile_marble` lub `floorresina` (żywica, połysk) | `plaster_e_painted_blend_01` lub `wall_brick_paint` (akcent za recepcją) | `ceiling_plaster_01` |
| Korytarz (Hall) | `floor_lino` | `plastere` | `office_ceiling_a` |
| Open office | `carpet_a` / `carpet_b` / `carpet_c` | `plastere` + dół `plaster_trim_01` | `office_ceiling_a` / `office_ceiling_b` / `ceilingtilesa` (płyty kasetonowe) |
| Kuchnia | `floortilec` (czyste płytki, da się zabarwić) | `plastere`; nad blatem `floor_tile_b` jako kafle | `office_ceiling_b` |
| Biuro stażysty (schowek) | `floor_lino` lub `floor_rubber` | `plasterd` (lekko brudny, „rośnie” z postępem do `plastere`) | `ceilingplaster03a` |
| 2. piętro (pokoje) | `floorlaminatea` lub `woodfloorherringbonea` | `plastere` | `office_ceiling_a` |
| Magazyn | `floor_concrete_a` lub `concrete_pol_01` | `concrete_hs_01` / `wall_brick_paint_02` | `concrete_ceiling` |
| Toaleta | `floortilec` | `floortilec` (kafle na ścianie) | `ceiling_plaster_01` |
| Schody | `concrete_pol_01` | — | — |
| Szyby / przeszklenia | — | `glass_a` (przezroczysta), `glass_opaque_a` (mleczna, do toalet) | — |
| Ramy, poręcze, lada | `metal_painted_c`, `metal_trim_clean` | | |
| Dach z zewnątrz | — | — | `roof_metal_panels_a1_hs` albo `concrete_ceiling` |

Uwaga: część materiałów ma wersje „Blend” (mieszanie dwóch warstw w Hammerze). Na blokach `dev/box` w scenie lepiej brać zwykłe wersje bez „Blend”, bo blend bez malowania wierzchołków pokaże zwykle tylko jedną warstwę (do sprawdzenia w edytorze).

## 5. Lista „dla Bartka”

1. Ekspres do kawy z dyszą, tacką i ekranem (najważniejszy, główna mechanika).
2. Dzbanek do mleka (spieniacz) z dzióbkiem.
3. Pojemnik na ziarna (hopper) i cukiernica.
4. Monitor biurowy (płaski, na nóżce). Dopiero jeśli inni autorzy odpadną po sprawdzeniu licencji, to samo dla klawiatury i myszy.
5. Drukarka biurowa / ksero.
6. Krzesło biurowe obrotowe.
7. Kanapa do lobby.
8. Oprawa świetlówkowa do sufitu kasetonowego.

## 6. Proponowana kolejność podmiany (każdy krok osobno, z akceptacją Bruna)

1. Materiały podłóg, ścian i sufitów (najwięcej efektu, zero ryzyka dla mechaniki).
2. Meble statyczne: biurka, regały, szafki, drzwi, poręcze, lodówka, toaleta.
3. Małe obiekty mechaniki z prefabów: kubek, pokrywka, paczka, pudła na regałach (sprawdzić w play mode, czy łapanie, odkładanie i sloty dalej działają).
4. Elementy od innych autorów, po sprawdzeniu licencji każdego.
5. Modele Bartka, gdy będą gotowe.

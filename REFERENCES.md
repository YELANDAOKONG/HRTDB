# HRTDB references

## Medication identity and routes

Catalog codes are local identifiers. Common routes describe examples found in the reviewed products. Product availability, strength and route can vary by formulation and country.

| Subject | Sources and use |
| --- | --- |
| GnRH agonists | [NCBI Bookshelf, GnRH analogues](https://www.ncbi.nlm.nih.gov/books/NBK547863/) and [Endotext, therapeutic options](https://www.ncbi.nlm.nih.gov/books/NBK279024/table/norm-abnorm-puberty.T.currently_availabl/?report=objectonly) cover leuprorelin (leuprolide), triptorelin, goserelin and histrelin. |
| Implant and nasal products | [Histrelin implant](https://www.accessdata.fda.gov/drugsatfda_docs/label/2025/022058s020lbl.pdf), [nafarelin nasal spray](https://www.medicines.org.uk/emc/product/1149/smpc), [buserelin nasal spray](https://www.medicines.org.uk/emc/files/pil.13751.pdf) and [buserelin injection](https://www.medicines.org.uk/emc/product/11242/smpc). |
| Injectable GnRH antagonists | EMA product information for [degarelix](https://www.ema.europa.eu/en/medicines/human/EPAR/firmagon), [cetrorelix](https://www.ema.europa.eu/en/medicines/human/EPAR/cetrotide) and [ganirelix](https://www.ema.europa.eu/en/documents/product-information/orgalutran-epar-product-information_en.pdf). |
| Oral GnRH antagonists | [Relugolix](https://www.ema.europa.eu/en/medicines/human/EPAR/orgovyx), [elagolix](https://www.accessdata.fda.gov/drugsatfda_docs/label/2023/210450s009lbl.pdf) and [linzagolix](https://www.ema.europa.eu/en/medicines/human/EPAR/yselty). |
| Estrone and estropipate | [Canadian clinician guide, p. 7](https://www.canada.ca/content/dam/dnd-mdn/documents/health/WDH_Clinician_Guide_Menopause.pdf#page=7) lists estrone vaginal cream. The [Ogen label](https://www.accessdata.fda.gov/drugsatfda_docs/label/2005/083220s041lbl.pdf) identifies oral estropipate as piperazine estrone sulfate and describes its labeled strength basis. |
| Estriol | [Ovestin tablets](https://www.medsafe.govt.nz/profs/datasheet/o/Ovestintab.pdf) and [estriol vaginal cream](https://www.medicines.org.uk/emc/medicine/28873/spc). |
| Metered gel | [EstroGel labeling](https://dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=762ac371-bb8b-47e7-b48f-e80d452c9dd4) distinguishes preparation weight per actuation from estradiol content. |

## Mass and concentration conventions

HRTDB uses average molecular weights in g/mol. For a monoester with one parent molecule per ester molecule, parent mass equals ester mass multiplied by parent molecular weight divided by ester molecular weight. This is a chemical mass calculation. Absorption, exposure and clinical effect require separate data.

| Parent | Parent mass | Ester codes and molecular weights |
| --- | ---: | --- |
| Estradiol | 272.38 | EB 376.5, EV 356.5, EC 396.58, EN 384.56, EU 440.7 |
| Testosterone | 288.42 | TC 412.61, TE 400.59, TU 456.7 |

The HRT-Recorder shared catalog supplies the ester values except EU. PubChem lists [estradiol undecylate](https://pubchem.ncbi.nlm.nih.gov/compound/19135), [estradiol cypionate](https://pubchem.ncbi.nlm.nih.gov/compound/9403) and [estradiol enanthate](https://pubchem.ncbi.nlm.nih.gov/compound/21070) at one decimal place. The existing laboratory constants use [PubChem](https://pubchem.ncbi.nlm.nih.gov/) average masses for estrone, estradiol, estriol, testosterone, dihydrotestosterone, DHEA, DHEA sulfate, progesterone, cortisol and aldosterone.

A percent strength uses grams per 100 g for a weight basis or grams per 100 mL for a volume basis. Enter 0.06 for 0.06%. Both yield 0.6 mg per corresponding preparation unit. The library keeps mass and volume separate. A patch or implant can carry a total load and a distinct release rate. A device's content alone cannot establish the amount delivered.

## Laboratory measurements

- Mayo Clinic Laboratories reports [serum estrone](https://www.mayocliniclabs.com/test-catalog/overview/81418/estrone-serum) in pg/mL and [unconjugated serum estriol](https://www.mayocliniclabs.com/test-catalog/Overview/81711) in ng/mL. The latter uses the code UE3.
- The [Endocrine Society guideline on hyperprolactinemia](https://academic.oup.com/jcem/article/96/2/273/2709487) gives 21.2 mIU/L per µg/L for assays calibrated to WHO standard 84/500. The corresponding factor is 21,200 IU/g. Other assay calibrations may differ.

## Software and data model references

Repository links point to the upstream projects. File links pin the revisions reviewed for this library.

| Project | Files reviewed | Relevance |
| --- | --- | --- |
| [Featherline](https://github.com/mkx173/Featherline) | [data-model.md](https://github.com/mkx173/Featherline/blob/41490a59bf8b756177c7549788e698f454b7df22/docs/data-model.md), [blood-tests.md](https://github.com/mkx173/Featherline/blob/41490a59bf8b756177c7549788e698f454b7df22/docs/blood-tests.md), [MedicationCatalog.kt](https://github.com/mkx173/Featherline/blob/41490a59bf8b756177c7549788e698f454b7df22/app/src/main/java/com/mkx/hrttracker/model/medication/MedicationCatalog.kt), [DoseInstructionCalculator.kt](https://github.com/mkx173/Featherline/blob/41490a59bf8b756177c7549788e698f454b7df22/app/src/main/java/com/mkx/hrttracker/model/medication/DoseInstructionCalculator.kt), [BloodTestCatalog.kt](https://github.com/mkx173/Featherline/blob/41490a59bf8b756177c7549788e698f454b7df22/app/src/main/java/com/mkx/hrttracker/model/bloodtest/BloodTestCatalog.kt) | Preparation units, package quantities, scheduled and actual doses, patch lifecycle, blood panels and calibration metadata. |
| [Kira HRT Tracker](https://github.com/xingqimiao/Kira-HRT-Tracker) | [logic.ts](https://github.com/xingqimiao/Kira-HRT-Tracker/blob/6f1091b42ec69f2e5e41572cbd51f77763138e5b/logic.ts), [hrt-import-export-protocol.zh-CN.md](https://github.com/xingqimiao/Kira-HRT-Tracker/blob/6f1091b42ec69f2e5e41572cbd51f77763138e5b/docs/hrt-import-export-protocol.zh-CN.md), [catalog.ts](https://github.com/xingqimiao/Kira-HRT-Tracker/blob/6f1091b42ec69f2e5e41572cbd51f77763138e5b/src/components/dose_form/catalog.ts), [DoseForm.tsx](https://github.com/xingqimiao/Kira-HRT-Tracker/blob/6f1091b42ec69f2e5e41572cbd51f77763138e5b/src/components/DoseForm.tsx), [gelProducts.ts](https://github.com/xingqimiao/Kira-HRT-Tracker/blob/6f1091b42ec69f2e5e41572cbd51f77763138e5b/src/utils/gelProducts.ts), [bodyJournal.ts](https://github.com/xingqimiao/Kira-HRT-Tracker/blob/6f1091b42ec69f2e5e41572cbd51f77763138e5b/src/utils/bodyJournal.ts) | Substance aliases, compound-mass input, route details, unknown doses, external IDs and observation fields. |
| [Oyama's HRT Tracker](https://github.com/SmirnovaOyama/Oyama-s-HRT-Tracker) | [types.ts](https://github.com/SmirnovaOyama/Oyama-s-HRT-Tracker/blob/e019def4b4714993059d9c6ade3ce01ace192e52/src/domain/types.ts), [constants.ts](https://github.com/SmirnovaOyama/Oyama-s-HRT-Tracker/blob/e019def4b4714993059d9c6ade3ce01ace192e52/src/domain/constants.ts), [types.ts](https://github.com/SmirnovaOyama/Oyama-s-HRT-Tracker/blob/e019def4b4714993059d9c6ade3ce01ace192e52/src/domain/calibration/types.ts) | Ester identifiers, device events, assay methods and calibration inputs. |
| [HRT-Recorder-PKcomponent-Test](https://github.com/LaoZhong-Mihari/HRT-Recorder-PKcomponent-Test) | [PKSharedCatalog.json](https://github.com/LaoZhong-Mihari/HRT-Recorder-PKcomponent-Test/blob/6136f4822c83334f22e8971f37321bdaabe2735c/PKSharedCatalog.json), [PK_MODEL_FINAL_PLAN.md](https://github.com/LaoZhong-Mihari/HRT-Recorder-PKcomponent-Test/blob/6136f4822c83334f22e8971f37321bdaabe2735c/PK_MODEL_FINAL_PLAN.md), [MedicationModels.swift](https://github.com/LaoZhong-Mihari/HRT-Recorder-PKcomponent-Test/blob/6136f4822c83334f22e8971f37321bdaabe2735c/HRT-Recorder/Medication/MedicationModels.swift), [RecordOnlyOralMedication.swift](https://github.com/LaoZhong-Mihari/HRT-Recorder-PKcomponent-Test/blob/6136f4822c83334f22e8971f37321bdaabe2735c/HRT-Recorder/Medication/RecordOnlyOralMedication.swift), [LabReportModels.swift](https://github.com/LaoZhong-Mihari/HRT-Recorder-PKcomponent-Test/blob/6136f4822c83334f22e8971f37321bdaabe2735c/HRT-Recorder/PlasmaConcentration/LabReportModels.swift), [README.md](https://github.com/LaoZhong-Mihari/HRT-Recorder-PKcomponent-Test/blob/6136f4822c83334f22e8971f37321bdaabe2735c/pk_research/README.md), [anchors_template.csv](https://github.com/LaoZhong-Mihari/HRT-Recorder-PKcomponent-Test/blob/6136f4822c83334f22e8971f37321bdaabe2735c/pk_research/data/anchors_template.csv) | Molecular weights, parent-equivalent convention, schedules, original laboratory text and separation of observations from model parameters. |

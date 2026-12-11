# AI & ML Foundations | Tech Nuances™

Course directory for the AI & ML Foundations course. The course notes explain the mathematics; these labs provide reproducible experiments and practice.

## Setup
Use Python 3.11 or 3.12. From the repository root:

```bash
cd AIMLFoundations
python -m venv .venv
```

Activate the environment: Windows PowerShell: `.\.venv\Scripts\Activate.ps1`; macOS/Linux: `source .venv/bin/activate`.

```bash
python -m pip install -r requirements.txt
python -m jupyter lab
```

Open the notebooks in their respective lab folders, select the environment's Python kernel, and run all cells in order. Each notebook imports the accompanying `implementation.py` from its own folder. No credentials, cloud services or external datasets are needed.

## Course modules
- [Module 2: Mathematical Foundations for Machine Learning](Module2MathematicalFoundations/README.md)

## Verify implementations
From the `AIMLFoundations/` course directory: `python -m pytest -q`.

The notebooks contain worked examples and independent learner exercises; implementation files contain reusable core functions. All random experiments use fixed seeds. Timing results vary across machines.

Maintained for Tech Nuances™. See the [repository home](../README.md) for the course catalogue and repository-wide information.

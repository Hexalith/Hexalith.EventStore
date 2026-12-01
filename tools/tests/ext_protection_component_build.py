"""Select the build mode for offline fixtures that compile Platform components."""

import os


def build_settings() -> tuple[str, str, dict[str, str]]:
    environment = os.environ.copy()
    # MSBuild folds environment property names and trims their values. If names
    # collide, select the stricter build mode whenever any variant enables CI.
    in_ci = any(
        name.lower() == 'ci' and value.strip().lower() == 'true'
        for name, value in environment.items()
    )
    configuration = environment.get('EXT_PROTECTION_INTEROP_CONFIGURATION', 'Release' if in_ci else 'Debug')
    project_references = environment.get('EXT_PROTECTION_INTEROP_PROJECT_REFERENCES', 'false' if in_ci else 'true')

    if configuration not in ('Debug', 'Release') or project_references not in ('true', 'false'):
        raise ValueError('Invalid offline interop build configuration')
    if in_ci and (configuration != 'Release' or project_references != 'false'):
        raise ValueError('Offline interop in CI requires Release assets and package references')

    return configuration, project_references, environment

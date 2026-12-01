"""Select the build settings for the offline Platform component fixtures."""
import os


def component_build_policy():
    ci = os.environ.get('CI', '').casefold() == 'true'
    configuration = os.environ.get('EXT_PROTECTION_INTEROP_CONFIGURATION', 'Release' if ci else 'Debug')
    project_references = os.environ.get('EXT_PROTECTION_INTEROP_PROJECT_REFERENCES', 'false' if ci else 'true')
    if configuration not in ('Debug', 'Release') or project_references not in ('true', 'false'):
        raise ValueError('Invalid offline interop build configuration')
    if ci and (configuration != 'Release' or project_references != 'false'):
        raise ValueError('Offline interop in CI requires Release assets and package references')
    return configuration, project_references

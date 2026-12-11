# Contribution Guidelines

Thank you for your interest in the Tech Nuances™ Hands-on Learning repository.

This repository is maintained by the Tech Nuances™ engineering team to ensure technical accuracy, implementation quality and consistency with the associated course content.

## Learner Participation

Learners are encouraged to:

- Experiment with and modify implementations locally.
- Explore alternative approaches and configurations.
- Report implementation errors and technical inaccuracies.
- Report dependency and environment-related issues.
- Suggest improvements to existing implementations.

Please use the GitHub Issues section to submit feedback and suggestions.

For security vulnerabilities, follow the private reporting process described in [SECURITY.md](./SECURITY.md).

## Repository Maintenance

Direct contributions and pull requests are restricted to authorized collaborators.

All contributions should adhere to the following principles:

- Maintain consistency with the associated course content.
- Prioritize readability, correctness and technical depth.
- Explain significant design and implementation decisions.
- Avoid unnecessary dependencies and abstractions.
- Maintain course-specific dependency isolation.
- Include appropriate tests and execution instructions.
- Preserve existing copyright and licensing notices.

## Repository Organization

- Each course maintains an independent directory.
- Modules and labs are organized within their corresponding course directory.
- Directory names use lowercase kebab-case.
- Dependencies and environment configurations are managed at the course level.
- Additional courses must be added to the root course catalogue.

## Development Workflow

1. Create a topic branch from the main branch.
2. Implement and validate the changes.
3. Update relevant documentation and tests.
4. Submit a pull request.
5. Review and resolve identified issues.
6. Squash merge the approved changes into the main branch.

Topic branches may be deleted manually once they are no longer required.

## Security Requirements

- Never commit credentials, API keys, access tokens or other secrets.
- Use environment variables or appropriate secret management mechanisms.
- Use placeholder values in configuration examples.
- Review new third-party dependencies before introducing them.
- Pin GitHub Actions to full-length commit SHAs.
- Grant workflow tokens only the permissions required.
- Do not include confidential or personally identifiable information in datasets, notebooks, logs or test outputs.

## Licensing

All contributions must comply with the repository's [LICENSE](./LICENSE).

Contributors must have the necessary rights and authorization to submit their contributions.

---

Tech Nuances™ — Product Thinking. Sound Engineering.

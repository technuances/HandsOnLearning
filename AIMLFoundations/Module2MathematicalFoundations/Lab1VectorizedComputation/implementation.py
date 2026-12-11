"""Core vector operations; no model training dependencies."""
import numpy as np


def dot_from_scratch(a, b):
    if len(a) != len(b):
        raise ValueError("Vectors must have equal length")
    return sum(float(x) * float(y) for x, y in zip(a, b))


def matvec_from_scratch(X, w):
    return np.array([dot_from_scratch(row, w) for row in X])


def fit_standardizer(X):
    X = np.asarray(X, dtype=float)
    if X.ndim != 2 or X.shape[0] == 0:
        raise ValueError("Expected a nonempty 2-D feature matrix")
    mean = X.mean(axis=0)
    std = X.std(axis=0)
    # A constant column becomes zero on the fitting data.
    scale = np.where(std == 0, 1.0, std)
    return mean, scale


def transform(X, mean, scale):
    return (np.asarray(X, dtype=float) - mean) / scale


def stable_softmax(z):
    z = np.asarray(z, dtype=float)
    exp = np.exp(z - np.max(z, axis=-1, keepdims=True))
    return exp / np.sum(exp, axis=-1, keepdims=True)

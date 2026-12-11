"""Small probability and statistics primitives."""
import math
import numpy as np


def conditional_probability(event, given):
    event, given = np.asarray(event, dtype=bool), np.asarray(given, dtype=bool)
    if event.shape != given.shape:
        raise ValueError("Event arrays must have the same shape")
    if given.sum() == 0:
        raise ValueError("Conditioning event must have positive count")
    return np.logical_and(event, given).sum() / given.sum()


def bayes_binary(prior, sensitivity, false_positive_rate):
    if not all(0 <= p <= 1 for p in (prior, sensitivity, false_positive_rate)):
        raise ValueError("Probabilities must be between zero and one")
    evidence = sensitivity * prior + false_positive_rate * (1 - prior)
    if evidence == 0:
        raise ValueError("Evidence has probability zero")
    return sensitivity * prior / evidence


def binomial_pmf(k, n, p):
    if n < 0 or not 0 <= p <= 1:
        raise ValueError("Invalid binomial parameters")
    if k < 0 or k > n:
        return 0.0
    return math.comb(n, k) * p**k * (1-p)**(n-k)


def sample_covariance(x, y):
    x, y = np.asarray(x, dtype=float), np.asarray(y, dtype=float)
    if x.ndim != 1 or x.shape != y.shape or x.size < 2:
        raise ValueError("Need paired one-dimensional samples of size >= 2")
    return np.sum((x-x.mean()) * (y-y.mean())) / (x.size-1)

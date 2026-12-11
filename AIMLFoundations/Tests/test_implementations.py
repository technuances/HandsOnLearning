import importlib.util
from pathlib import Path
import numpy as np
import pytest

MODULE = Path(__file__).resolve().parents[1] / 'Module2MathematicalFoundations'

def load(folder):
    spec = importlib.util.spec_from_file_location(folder, MODULE / folder / 'implementation.py')
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod

v=load('Lab1VectorizedComputation')
g=load('Lab2GradientsAndOptimization')
p=load('Lab3ProbabilityAndStatistics')

def test_matvec():
    X=np.array([[1,2],[3,4]])
    np.testing.assert_allclose(v.matvec_from_scratch(X,[2,3]),X @ [2,3])
    with pytest.raises(ValueError): v.dot_from_scratch([1],[1,2])

def test_standardizer_constant():
    X=np.array([[1,2],[3,2]])
    mean,scale=v.fit_standardizer(X)
    np.testing.assert_allclose(v.transform(X,mean,scale),[[-1,0],[1,0]])

def test_softmax():
    x=np.array([[1000,1001],[1,2]])
    np.testing.assert_allclose(v.stable_softmax(x).sum(axis=1),[1,1])
    np.testing.assert_allclose(v.stable_softmax(x),v.stable_softmax(x+500))

def test_gradient():
    x=np.array([1.5,2.5])
    np.testing.assert_allclose(g.numerical_gradient(g.quadratic,x),g.quadratic_gradient(x),atol=1e-7)

def test_convergence():
    path,loss=g.gradient_descent(g.quadratic,g.quadratic_gradient,[0,0],.1,100)
    np.testing.assert_allclose(path[-1],[3,-1],atol=1e-8)
    assert loss[-1] < 1e-16
    _,bad=g.gradient_descent(g.quadratic,g.quadratic_gradient,[0,0],.3,30)
    assert bad[-1]>bad[0]

def test_bayes():
    assert p.bayes_binary(.01,.9,.05)==pytest.approx(.009/.0585)
    with pytest.raises(ValueError): p.bayes_binary(0,0,0)

def test_conditional():
    assert p.conditional_probability([1,1,0],[1,0,1])==.5
    with pytest.raises(ValueError): p.conditional_probability([1],[0])

def test_binomial():
    assert sum(p.binomial_pmf(k,10,.3) for k in range(11))==pytest.approx(1)

def test_covariance():
    assert p.sample_covariance([1,2,3],[2,4,6])==pytest.approx(2)
